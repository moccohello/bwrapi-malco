using System.Collections.Generic;
using BwrApi.Client;
using BwrApi.Native;
using Malco.Data;
using Malco.Diagnostics;

namespace Malco.Link
{
    internal sealed class UnexploredUnits
    {
        private const byte NeutralPlayer = 11;
        private const uint Fogged = UnitTypeTable.Building | UnitTypeTable.ResourceContainer;

        public const BwrSource Sources = BwrSource.Units | BwrSource.DatUnits;

        private readonly List<ulong> _ids = new List<ulong>();
        private readonly BwrCommandBatch _command = new BwrCommandBatch();
        private readonly ulong[] _sent = new ulong[1];
        private uint? _shown;
        private uint? _sentMatch;
        private bool _warned;

        public void Forget()
        {
            _shown = null;
            _sentMatch = null;
            _warned = false;
        }

        public void Show(BwrSession session, in BwrFrame frame)
        {
            if (_shown == frame.MatchId) return;
            try
            {
                if (_sentMatch == frame.MatchId)
                {
                    Settle(session.ResultPoll(_sent[0]), frame.MatchId);
                    return;
                }

                Send(session, in frame);
            }
            catch (BwrException error) when (error.Status != BwrStatus.Gone)
            {
                _sentMatch = null;
                Warn(error.Status + " " + error.Message);
            }
        }

        private void Settle(BwrOutcome outcome, uint match)
        {
            if (outcome.State == BwrResultState.Pending) return;
            _sentMatch = null;
            if (outcome.State == BwrResultState.Ok) _shown = match;
            else Warn(outcome.State + " " + outcome.Message);
        }

        private void Send(BwrSession session, in BwrFrame frame)
        {
            if (!(frame.Units is BwrUnits units) || !(frame.DatUnits is BwrDatUnits types)) return;
            var kinds = types.SpecialAbilityFlags;
            var owners = units.Owner;
            var unitTypes = units.UnitType;
            _ids.Clear();
            for (var row = 0; row < owners.Length; row++)
            {
                var type = unitTypes[row];
                if (owners[row] == NeutralPlayer && type < kinds.Length && (kinds[type] & Fogged) != 0) _ids.Add(units.Id[row]);
            }

            if (_ids.Count == 0)
            {
                _shown = frame.MatchId;
                return;
            }

            _command.Clear();
            _command.AddFogSprites(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_ids));
            session.Submit(_command, _sent);
            _sentMatch = frame.MatchId;
        }

        private void Warn(string reason)
        {
            if (_warned) return;
            _warned = true;
            AppLog.Warn("unexplored units failed: " + reason);
        }
    }
}
