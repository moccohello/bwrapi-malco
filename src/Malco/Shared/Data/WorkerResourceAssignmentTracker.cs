using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Malco.Data
{
    internal sealed class WorkerResourceAssignmentTracker
    {
        internal struct Assignment
        {
            public ulong Resource;
            public int LastObservedFrame;
        }

        private readonly Dictionary<ulong, Assignment> _assignments = new Dictionary<ulong, Assignment>();

        public bool TryGet(ulong worker, out ulong resource)
        {
            if (_assignments.TryGetValue(worker, out var assignment))
            {
                resource = assignment.Resource;
                return true;
            }

            resource = 0;
            return false;
        }

        public void Set(ulong worker, ulong resource, int observedFrame)
        {
            ref var assignment = ref CollectionsMarshal.GetValueRefOrAddDefault(_assignments, worker, out _);
            assignment.Resource = resource;
            assignment.LastObservedFrame = observedFrame;
        }

        public void Remove(ulong worker) => _assignments.Remove(worker);
        public void Clear() => _assignments.Clear();

        public void PruneMissing(HashSet<ulong> observedWorkers, int observedFrame, int retentionFrames)
        {
            foreach (var pair in _assignments)
            {
                if (observedWorkers.Contains(pair.Key)) continue;

                var age = observedFrame >= pair.Value.LastObservedFrame
                    ? observedFrame - pair.Value.LastObservedFrame
                    : int.MaxValue;
                if (age > retentionFrames)
                {
                    // Removing the current entry does not invalidate the enumerator.
                    _assignments.Remove(pair.Key);
                }
            }
        }

        public Dictionary<ulong, Assignment>.ValueCollection Assignments => _assignments.Values;
    }
}
