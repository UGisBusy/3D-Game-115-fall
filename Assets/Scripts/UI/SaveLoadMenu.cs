using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>
    /// The Save Load page: one card per profile (SaveSystem), showing its progress, with Select and Reset.
    ///  - The selected profile's card keeps its full brightness; the others are tinted a little darker
    ///    (Unselected Tint). The selected one's Select button is greyed out and reads In Use Label.
    ///  - Reset asks first: the first click turns it into Confirm Label for Confirm Time seconds; a second click
    ///    wipes the profile (back to a new game).
    /// Refreshes every time the page opens. Raises MenuEvents.SaveFileSelected / SaveFileDeleted.
    /// Put it on the Save Load panel.
    /// </summary>
    public class SaveLoadMenu : MonoBehaviour
    {
        [System.Serializable]
        private class Slot
        {
            public TMP_Text progress;
            public Button selectButton;
            public TMP_Text selectLabel;
            public Button resetButton;
            public TMP_Text resetLabel;
        }

        [SerializeField]
        private Slot[] slots = new Slot[SaveSystem.ProfileCount];

        [SerializeField]
        private string selectText = "Select";

        [SerializeField]
        private string inUseText = "In Use";

        [SerializeField]
        private string resetText = "Reset";

        [SerializeField]
        private string confirmText = "Sure?";

        [Tooltip("Seconds the Reset button waits for the second click.")]
        [SerializeField]
        private float confirmTime = 3f;

        [SerializeField]
        private string newGameText = "New game";

        [Tooltip(
            "Tint of the profiles that are not selected (white = unchanged; darker = the selected one stands out more)."
        )]
        [SerializeField]
        private Color unselectedTint = new(0.84f, 0.8f, 0.75f, 1f);

        private int confirming = -1; // the slot whose Reset waits for its second click
        private float confirmLeft;

        private void Awake()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                int index = i;
                if (slots[i]?.selectButton != null)
                    slots[i].selectButton.onClick.AddListener(() => OnSelect(index));
                if (slots[i]?.resetButton != null)
                    slots[i].resetButton.onClick.AddListener(() => OnReset(index));
            }
        }

        private void OnEnable()
        {
            confirming = -1;
            Refresh();
        }

        private void Update()
        {
            if (confirming < 0)
                return;
            confirmLeft -= Time.unscaledDeltaTime;
            if (confirmLeft <= 0f)
            {
                confirming = -1;
                Refresh();
            }
        }

        private void OnSelect(int index)
        {
            SaveSystem.SelectedProfile = index;
            confirming = -1;
            MenuEvents.RaiseSaveFileSelected(index);
            Refresh();
        }

        private void OnReset(int index)
        {
            if (confirming != index)
            {
                confirming = index; // first click: ask
                confirmLeft = confirmTime;
                Refresh();
                return;
            }
            confirming = -1;
            SaveSystem.Reset(index);
            MenuEvents.RaiseSaveFileDeleted(index);
            Refresh();
        }

        private void Refresh()
        {
            int selected = SaveSystem.SelectedProfile;
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (slot == null)
                    continue;
                bool exists = SaveSystem.Exists(i);
                if (slot.progress != null)
                    slot.progress.text = exists ? Describe(SaveSystem.Load(i)) : newGameText;

                bool inUse = i == selected;
                Image card = Card(slot);
                if (card != null)
                    card.color = inUse ? Color.white : unselectedTint;
                if (slot.selectButton != null)
                    slot.selectButton.interactable = !inUse;
                if (slot.selectLabel != null)
                    slot.selectLabel.text = inUse ? inUseText : selectText;

                if (slot.resetButton != null)
                    slot.resetButton.interactable = exists; // nothing to wipe on a new game
                if (slot.resetLabel != null)
                    slot.resetLabel.text = confirming == i ? confirmText : resetText;
            }
        }

        // the profile's card: the image its Select button sits on
        private static Image Card(Slot slot)
        {
            Transform parent =
                slot.selectButton != null ? slot.selectButton.transform.parent : null;
            return parent != null ? parent.GetComponent<Image>() : null;
        }

        // Normal progress, with the Easy progress after it in brackets when there is any.
        private string Describe(SaveSystem.Profile p)
        {
            SaveSystem.Progress easy = p.easy ?? new SaveSystem.Progress();
            string obstacle = Obstacle(p);
            if (easy.obstacleCheckpoint >= 0)
                obstacle += $" (Easy: {Obstacle(easy)})";
            string combat = Combat(p.combatCheckpoint);
            if (easy.combatCheckpoint >= 0)
                combat += $" (Easy: {Combat(easy.combatCheckpoint)})";
            return $"Obstacle Level: {obstacle}\nCombat Level: {combat}";
        }

        // checkpoint 0 is where the Obstacle level starts. Icons, so the Crystals fit on the same line:
        // the TMP Sprite Asset Resources/Sprite Assets/ProfileIcons.
        private static string Obstacle(SaveSystem.Progress p)
        {
            string obstacle =
                p.obstacleCheckpoint < 0 ? "not started"
                : p.obstacleCheckpoint == 0 ? "Start"
                : $"<sprite=\"ProfileIcons\" name=\"Checkpoint\"> {p.obstacleCheckpoint}";
            if (p.obstacleCheckpoint >= 0)
                obstacle +=
                    $"   <sprite=\"ProfileIcons\" name=\"Crystal\"> {p.obstacleCrystals.Length}";
            return obstacle;
        }

        private static string Combat(int checkpoint) =>
            checkpoint < 0 ? "not started" : $"wave {checkpoint + 1}";
    }
}
