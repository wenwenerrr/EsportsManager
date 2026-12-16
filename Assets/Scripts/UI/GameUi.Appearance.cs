using EsportsManager.Avatars;
using EsportsManager.Session;

namespace EsportsManager.UI
{
    /// <summary>
    /// Surgery and kit pop-ups (design/gdd/appearance.md): draft state the pop-ups edit; every change of the game goes through
    /// <see cref="GameSession.PerformSurgery"/> / <see cref="GameSession.ChangeKit"/>. No rules here.
    /// </summary>
    public sealed partial class GameUi
    {
        /// <summary>Player in the surgery pop-up, or null.</summary>
        public long? SurgeryPlayer { get; private set; }
        /// <summary>The target appearance being edited.</summary>
        public Appearance SurgeryDraft { get; private set; }
        /// <summary>Last surgery result or refusal (null = none).</summary>
        public string SurgeryNote { get; private set; }
        /// <summary>True when <see cref="SurgeryNote"/> is a refusal or a failure.</summary>
        public bool SurgeryNoteBad { get; private set; }
        /// <summary>Surgery pop-up visible.</summary>
        public bool SurgeryPopupOpen => Stack.Contains(ScreenId.SurgeryPopup);

        /// <summary>The kit being edited.</summary>
        public Kit KitDraft { get; private set; }
        /// <summary>Last kit result or refusal.</summary>
        public string KitNote { get; private set; }
        /// <summary>True when <see cref="KitNote"/> is a refusal.</summary>
        public bool KitNoteBad { get; private set; }
        /// <summary>Kit pop-up visible.</summary>
        public bool KitPopupOpen => Stack.Contains(ScreenId.KitPopup);

        /// <summary>Opens the surgery pop-up for a rostered player (no-op without an appearance config).</summary>
        public void OpenSurgery(long id)
        {
            var p = Session.RosterPlayer(id);
            if (p == null || Session.Appearances == null) return;
            SurgeryPlayer = id;
            SurgeryDraft = Session.AppearanceOf(p).Clone();
            SurgeryNote = null; SurgeryNoteBad = false;
            if (!SurgeryPopupOpen) Stack.Push(new UiScreen(ScreenId.SurgeryPopup, true, r => SurgeryPopup.Build(this, r)));
            Refresh();
        }

        /// <summary>Steps a slot of the draft to the previous (-1) or next (+1) option.</summary>
        public void StepSurgerySlot(string slotId, int dir)
        {
            if (SurgeryDraft == null) return;
            var slot = Session.Appearances.Config.GetSlot(slotId);
            if (!slot.changeable) return;
            int i = 0;
            for (int k = 0; k < slot.options.Length; k++) if (slot.options[k].id == SurgeryDraft[slotId]) i = k;
            int n = slot.options.Length;
            SurgeryDraft[slotId] = slot.options[((i + dir) % n + n) % n].id;
            SurgeryNote = null;
            Refresh();
        }

        /// <summary>Resets the draft to the player's current appearance.</summary>
        public void ResetSurgery()
        {
            var p = SurgeryPlayer == null ? null : Session.RosterPlayer(SurgeryPlayer.Value);
            if (p == null) return;
            SurgeryDraft = Session.AppearanceOf(p).Clone();
            SurgeryNote = null;
            Refresh();
        }

        /// <summary>Performs the drafted surgery; the pop-up stays open and shows the result.</summary>
        public void ConfirmSurgery()
        {
            if (SurgeryPlayer == null) return;
            var res = Session.PerformSurgery(SurgeryPlayer.Value, SurgeryDraft, out var err);
            if (res == null) { SurgeryNote = UiStrings.SurgeryErrorText(err); SurgeryNoteBad = true; Refresh(); return; }
            string before = UiKit.Int(res.LooksBefore), after = UiKit.Int(res.LooksAfter), paid = UiKit.Yuan(res.Paid);
            if (res.FailedSlots.Count == 0)
            {
                SurgeryNote = string.Format(UiStrings.SurgeryDoneFormat, before, after, paid);
                SurgeryNoteBad = false;
            }
            else
            {
                var names = new System.Collections.Generic.List<string>();
                foreach (var id in res.FailedSlots) names.Add(Session.Appearances.Config.GetSlot(id).procedure);
                SurgeryNote = string.Format(UiStrings.SurgeryFailedFormat, string.Join("、", names), before, after, paid);
                SurgeryNoteBad = true;
            }
            SurgeryDraft = res.After.Clone();
            Refresh();
        }

        /// <summary>Closes the surgery pop-up.</summary>
        public void CloseSurgery()
        {
            SurgeryPlayer = null; SurgeryDraft = null; SurgeryNote = null;
            if (Stack.IsTop(ScreenId.SurgeryPopup)) Stack.Pop();
            Refresh();
        }

        /// <summary>Opens the kit pop-up with the club's current kit.</summary>
        public void OpenKit()
        {
            if (Session.Appearances == null || Session.PlayerClub == null) return;
            KitDraft = Session.KitOf(Session.PlayerClub).Clone();
            KitNote = null; KitNoteBad = false;
            if (!KitPopupOpen) Stack.Push(new UiScreen(ScreenId.KitPopup, true, r => KitPopup.Build(this, r)));
            Refresh();
        }

        /// <summary>Sets one field of the kit draft: 0 cut, 1 pattern, 2 primary, 3 secondary.</summary>
        public void SetKitField(int field, string id)
        {
            if (KitDraft == null) return;
            switch (field)
            {
                case 0: KitDraft.Cut = id; break;
                case 1: KitDraft.Pattern = id; break;
                case 2: KitDraft.Primary = id; break;
                default: KitDraft.Secondary = id; break;
            }
            KitNote = null;
            Refresh();
        }

        /// <summary>Saves the drafted kit (pays the fee); the pop-up closes on success.</summary>
        public void ConfirmKit()
        {
            if (KitDraft == null) return;
            var e = Session.ChangeKit(KitDraft);
            if (e != KitError.None) { KitNote = UiStrings.KitErrorText(e); KitNoteBad = true; Refresh(); return; }
            CloseKit();
            Say(UiStrings.KitSaved, false);
        }

        /// <summary>Closes the kit pop-up without saving.</summary>
        public void CloseKit()
        {
            KitDraft = null; KitNote = null;
            if (Stack.IsTop(ScreenId.KitPopup)) Stack.Pop();
            Refresh();
        }
    }
}
