namespace EsportsManager.UI
{
    /// <summary>Relationship pop-up commands (design/gdd/relationships.md). Display only: no rules here.</summary>
    public sealed partial class GameUi
    {
        /// <summary>Relationship pop-up visible.</summary>
        public bool RelationsPopupOpen => Stack.Contains(ScreenId.RelationsPopup);

        /// <summary>Opens the relationship pop-up.</summary>
        public void OpenRelations()
        {
            if (Session.Team == null) return;
            if (!RelationsPopupOpen) Stack.Push(new UiScreen(ScreenId.RelationsPopup, true, r => RelationsPopup.Build(this, r)));
            Refresh();
        }

        /// <summary>Closes the relationship pop-up.</summary>
        public void CloseRelations()
        {
            if (Stack.IsTop(ScreenId.RelationsPopup)) Stack.Pop();
            Refresh();
        }
    }
}
