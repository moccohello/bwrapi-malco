using System;
using System.Collections.Generic;
using System.Threading;
using Malco.Configuration;
using Malco.Configuration.Models;
using Malco.Diagnostics;
using Malco.Integration.Telemetry;
using Malco.Localization;
using Malco.Scene;
using Malco.Settings.Contracts;
using Malco.Settings.Controller;
using Malco.Telemetry;

namespace Malco.Settings
{
    internal sealed class SettingsHub
    {
        private readonly object _sync = new object();
        private readonly SettingsController _controller;
        private readonly HudLayoutFileStore _store;
        private readonly MalcoTelemetryIntegration _telemetry;
        private Action<SceneSettings> _publish;
        private volatile bool _hudVisible = true;
        private bool _languageChosen;

        public SettingsHub(SettingsController controller, HudLayoutFileStore store, MalcoTelemetryIntegration telemetry, bool languageChosen)
        {
            _controller = controller;
            _store = store;
            _telemetry = telemetry;
            _languageChosen = languageChosen;
        }

        public HudLayoutSnapshot Snapshot => _controller.Capture();

        public bool HudVisible => _hudVisible;

        public SceneSettings Current() => new SceneSettings(_hudVisible, Snapshot);

        public void PublishTo(Action<SceneSettings> publish)
        {
            Volatile.Write(ref _publish, publish);
            Publish();
        }

        public void SetHudVisible(bool visible)
        {
            lock (_sync)
            {
                if (_hudVisible == visible) return;
                _hudVisible = visible;
                Publish();
            }
        }

        public bool Apply(SettingsEdit edit) => Apply(new[] { edit });

        public bool Apply(IReadOnlyList<SettingsEdit> edits)
        {
            lock (_sync)
            {
                var changed = false;
                foreach (var edit in edits)
                {
                    if (!_controller.ApplyEdit(edit)) continue;
                    changed = true;
                    if (edit.Kind == SettingsEditKind.SetLanguage)
                    {
                        _languageChosen = true;
                        UiText.Initialize(Snapshot.Language);
                    }
                }

                if (!changed) return false;
                var save = _store.Save(Snapshot);
                if (!save.Succeeded)
                {
                    AppLog.Warn("settings save failed: " + save.Message);
                    _telemetry?.Error(TelemetryErrorKind.SettingsSaveFailed);
                }

                Publish();
                return true;
            }
        }

        public void FollowGameLocale(string locale)
        {
            if (string.IsNullOrEmpty(locale)) return;
            lock (_sync)
            {
                if (_languageChosen) return;
                _languageChosen = true;
                Apply(SettingsEdit.SetLanguage(MalcoPreferenceValues.LanguageForGameLocale(locale)));
            }
        }

        private void Publish() => Volatile.Read(ref _publish)?.Invoke(Current());
    }
}
