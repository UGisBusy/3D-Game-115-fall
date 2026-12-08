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

        // One line per level, each record as Easy over Normal (the Easy number raised in green, the Normal one
        // lowered in red, a 45 degree fraction slash between them):
        //   Obstacle: [flag] Checkpoint reached   [crystal] Crystals collected
        //   Combat:   [sword] Waves cleared
        // The icons line up in columns (em = the font size). Icons are the TMP Sprite Asset
        // Resources/Sprite Assets/ProfileIcons. Nothing saved counts as 0.
        private const string IconColumn = "<pos=5em>";
        private const string CrystalColumn = "<pos=9.5em>";

        private static string Describe(SaveSystem.Profile p)
        {
            SaveSystem.Progress easy = p.easy ?? new SaveSystem.Progress();
            string obstacle =
                $"{IconColumn}{Icon("Checkpoint")} {Record(Checkpoint(easy), Checkpoint(p))}"
                + $"{CrystalColumn}{Icon("Crystal")} {Record(Crystals(easy), Crystals(p))}";
            string combat = $"{IconColumn}{Icon("Sword")} {Record(Waves(easy), Waves(p))}";
            return $"Obstacle:{obstacle}\nCombat:{combat}";
        }

        private static string Icon(string name) => $"<sprite=\"ProfileIcons\" name=\"{name}\">";

        // Offsets center both numbers on the slash (Liberation Sans, slash at 125%): the slash's middle sits higher
        // than the numbers' and it leans into the space after it, so Normal is lowered less and moved back a little.
        private static string Record(int easy, int normal) =>
            $"<voffset=0.38em><b><color={GameDifficulty.EasyColor}>{easy}</color></b></voffset>"
            + "<size=125%>\u2044</size><space=-0.06em>"
            + $"<voffset=-0.22em><b><color={GameDifficulty.NormalColor}>{normal}</color></b></voffset>";

        // the active Checkpoint's number (0 = where the level starts)
        private static int Checkpoint(SaveSystem.Progress p) => Mathf.Max(0, p.obstacleCheckpoint);

        private static int Crystals(SaveSystem.Progress p) =>
            p.obstacleCheckpoint < 0 ? 0 : p.obstacleCrystals.Length;

        // the saved Wave is the one in progress (0-based), so it is also how many are cleared
        private static int Waves(SaveSystem.Progress p) => Mathf.Max(0, p.combatCheckpoint);
    }
}
