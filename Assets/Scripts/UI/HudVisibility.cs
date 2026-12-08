using UnityEngine;

namespace UISystem
{
    /// <summary>
    /// Shows or hides the HUD as the HUD setting says (GameSettings).
    /// Also hidden while a screen covers it (LevelUIManager: the Settings Screen). The HUD keeps working while hidden.
    /// This will be putted on the HUD's Canvas.
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public class HudVisibility : MonoBehaviour
    {
        private bool covered;

        private void OnEnable()
        {
            GameSettings.Changed += Apply;
            Apply();
        }

        private void OnDisable()
        {
            GameSettings.Changed -= Apply;
        }

        public void SetCovered(bool covered)
        {
            this.covered = covered;
            Apply();
        }

        // Gets the Canvas each time instead of in Awake: LevelUIManager's Awake can call SetCovered before ours runs.
        // It only runs when something changes.
        private void Apply()
        {
            GetComponent<Canvas>().enabled = GameSettings.Current.showHud && !covered;
        }
    }
}
