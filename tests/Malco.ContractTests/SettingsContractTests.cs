using Malco.Settings.Contracts;
using Xunit;

namespace Malco.ContractTests
{
    public sealed class SettingsContractTests
    {
        [Fact]
        public void GroupEditRejectsBlankTargets()
        {
            Assert.True(SettingsEdit.SetItemsShown(new[] { "workers", "units" }, true).HasTarget);
            Assert.False(SettingsEdit.SetItemsShown(new[] { "workers", " " }, true).HasTarget);
            Assert.False(SettingsEdit.SetItemsShown(new string[0], true).HasTarget);
        }

        [Fact]
        public void KeyedEditRequiresAKeyAndOtherEditsDoNot()
        {
            Assert.True(SettingsEdit.SetWidgetEnabled("workers", true).HasTarget);
            Assert.False(SettingsEdit.SetWidgetEnabled(" ", true).HasTarget);
            Assert.True(SettingsEdit.SetLanguage("ko_KR").HasTarget);
            Assert.True(SettingsEdit.ResetToDefaults().HasTarget);
        }
    }
}
