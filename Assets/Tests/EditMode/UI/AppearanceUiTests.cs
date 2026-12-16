using System.IO;
using System.Linq;
using EsportsManager.Avatars;
using EsportsManager.Session;
using EsportsManager.UI;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace EsportsManager.Tests.UI
{
    /// <summary>design/gdd/appearance.md UI: portraits on the cards, the surgery pop-up and the kit pop-up through <see cref="GameUi"/>.</summary>
    public class AppearanceUiTests
    {
        private static string Data(string f) => File.ReadAllText("Assets/Data/" + f);

        private static (GameSession s, GameUi ui, VisualElement root) Start(int seed, bool looks = true)
        {
            var s = GameSession.FromJson(Data("player_config.json"), Data("team_config.json"), Data("segment_config.json"),
                Data("match_config.json"), Data("event_config.json"), Data("league_config.json"), seed);
            if (looks) s.SetAppearanceConfig(AppearanceConfig.FromJson(Data("appearance_config.json")));
            var root = new VisualElement();
            var ui = new GameUi(root, s, () => 0.0) { FlowGuardSeconds = 0 };
            ui.ClosePopups();
            ui.Refresh();
            return (s, ui, root);
        }

        [Test]
        public void MainScreen_EveryCard_HasAPortraitAndTheKitButton()
        {
            var (s, _, root) = Start(20261124);
            foreach (var p in s.Team.Roster) Assert.IsNotNull(root.Q("portrait-" + p.Id), p.Name);
            Assert.IsNotNull(root.Q("kit-button"));
        }

        [Test]
        public void MainScreen_WithoutAppearanceConfig_HasNoPortraits()
        {
            var (s, _, root) = Start(20261124, false);
            Assert.IsNull(root.Q("portrait-" + s.Team.Roster[0].Id));
            Assert.IsNull(root.Q("kit-button"));
        }

        [Test]
        public void SurgeryPopup_StepHairAndConfirm_ChargesAndShowsResult()
        {
            var (s, ui, root) = Start(20261125);
            var p = s.Team.Roster.First(x => x.Age >= 18);
            ui.OpenSurgery(p.Id);
            Assert.IsNotNull(root.Q("surgery-popup"));
            Assert.IsNotNull(root.Q("slot-" + AppearanceSlots.Skin));
            string before = s.AppearanceOf(p)[AppearanceSlots.Hair];
            ui.StepSurgerySlot(AppearanceSlots.Hair, +1);
            Assert.IsNotNull(root.Q("surgery-total"));
            long funds = s.Team.Funds;
            ui.ConfirmSurgery();
            Assert.AreNotEqual(before, p.Appearance[AppearanceSlots.Hair]);
            Assert.AreEqual(5000, funds - s.Team.Funds);
            Assert.IsNotNull(root.Q("surgery-note"));
            ui.CloseSurgery();
            Assert.IsNull(root.Q("surgery-popup"));
        }

        [Test]
        public void SurgeryPopup_SkinCannotBeStepped()
        {
            var (s, ui, _) = Start(20261126);
            var p = s.Team.Roster[0];
            ui.OpenSurgery(p.Id);
            string skin = ui.SurgeryDraft[AppearanceSlots.Skin];
            ui.StepSurgerySlot(AppearanceSlots.Skin, +1);
            Assert.AreEqual(skin, ui.SurgeryDraft[AppearanceSlots.Skin]);
        }

        [Test]
        public void KitPopup_FirstSaveIsFree_ThenRefusedOutsideTheWindow()
        {
            var (s, ui, root) = Start(20261127);
            ui.OpenKit();
            Assert.IsNotNull(root.Q("kit-popup"));
            Assert.IsNotNull(root.Q("kit-preview"));
            ui.SetKitField(0, ui.KitDraft.Cut == "racing" ? "polo" : "racing");
            long funds = s.Team.Funds;
            ui.ConfirmKit();
            Assert.IsNull(root.Q("kit-popup"));
            Assert.AreEqual(funds, s.Team.Funds);
            Assert.IsTrue(s.PlayerClub.KitCustomized);
            ui.OpenKit();
            ui.SetKitField(1, ui.KitDraft.Pattern == "solid" ? "vstripes" : "solid");
            ui.ConfirmKit();
            Assert.IsNotNull(root.Q("kit-note"));
            Assert.AreEqual(funds, s.Team.Funds);
        }
    }
}
