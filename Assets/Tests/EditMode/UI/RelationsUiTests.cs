using System.IO;
using EsportsManager.Avatars;
using EsportsManager.Session;
using EsportsManager.Teams;
using EsportsManager.UI;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace EsportsManager.Tests.UI
{
    /// <summary>design/gdd/relationships.md AC10: the relationship pop-up through <see cref="GameUi"/>.</summary>
    public class RelationsUiTests
    {
        private static string Data(string f) => File.ReadAllText("Assets/Data/" + f);

        private static (GameSession s, GameUi ui, VisualElement root) Start(int seed)
        {
            var s = GameSession.FromJson(Data("player_config.json"), Data("team_config.json"), Data("segment_config.json"),
                Data("match_config.json"), Data("event_config.json"), Data("league_config.json"), seed);
            s.SetAppearanceConfig(AppearanceConfig.FromJson(Data("appearance_config.json")));
            var root = new VisualElement();
            var ui = new GameUi(root, s, () => 0.0) { FlowGuardSeconds = 0 };
            ui.ClosePopups();
            ui.Refresh();
            return (s, ui, root);
        }

        [Test]
        public void RelationsPopup_ShowsNotablePairsWithCpBadge_AndCloses()
        {
            var (s, ui, root) = Start(20261128);
            Assert.IsNotNull(root.Q("relations-button"));
            var t = s.Team; var r = t.Roster;
            t.AddRelationship(r[0], r[1], 80f - t.GetRelationship(r[0], r[1]));
            t.SetCp(r[0], r[1], CpKind.Sweet);
            t.AddRelationship(r[2], r[3], -70f - t.GetRelationship(r[2], r[3]));
            ui.OpenRelations();
            Assert.IsNotNull(root.Q("relations-popup"));
            var cp = root.Q("pair-" + r[0].Id + "-" + r[1].Id);
            Assert.IsNotNull(cp);
            Assert.IsNotNull(cp.Q("cp-badge"));
            var feud = root.Q("pair-" + r[2].Id + "-" + r[3].Id);
            Assert.IsNotNull(feud);
            Assert.AreEqual(UiStrings.TierName(RelationTier.Feud), feud.Q<Label>("tier").text);
            Assert.AreEqual(r[0].Id, s.RelationsView()[0].A.Id, "CPs first");
            ui.CloseRelations();
            Assert.IsNull(root.Q("relations-popup"));
        }
    }
}
