using PlayerSystem;
using UnityEngine;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>
    /// The combat level's Fireball panel: the count as "left / max", and one fireball icon per Fireball the Bow can hold.
    ///   A Fireball is left       -> its icon is in full color on a grey tile
    ///   Fired (or not picked up) -> its icon and tile are darkened
    /// Only as many as the Bow's max are shown. Updated from PlayerEvents.ArrowsChanged
    /// (fired, picked up, refilled on spawn).
    /// A slot is a tile (the slot's own Image) with the fireball icon as its child Image.
    /// </summary>
    public class FireballPanel : MonoBehaviour
    {
        [Tooltip("The Player whose Bow is counted (for its max).")]
        [SerializeField]
        private Player player;

        [SerializeField]
        private Text countText;

        [Tooltip(
            "One slot per Fireball, left to right. Each has the fireball icon as a child Image."
        )]
        [SerializeField]
        private Image[] slots;

        [Header("Loaded")]
        [Tooltip("The tile behind a loaded icon (the Crystal panel's grey). Clear = no tile.")]
        [SerializeField]
        private Color tileColor = new(0.27f, 0.33f, 0.37f);

        [Tooltip("Multiplies the icon's own colors: white = as drawn.")]
        [SerializeField]
        private Color loadedColor = Color.white;

        [Header("Fired")]
        [Tooltip("The tile behind a fired (missing) icon, darker than the loaded one.")]
        [SerializeField]
        private Color emptyTileColor = new(0.13f, 0.16f, 0.18f);

        [SerializeField]
        private Color emptyColor = new(0.3f, 0.3f, 0.3f, 0.6f);

        private Image[] icons;

        private void Awake()
        {
            icons = new Image[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].color = tileColor;
                foreach (Transform child in slots[i].transform)
                {
                    if (child.TryGetComponent(out Image icon))
                    {
                        icons[i] = icon;
                        break;
                    }
                }
            }
        }

        private void OnEnable()
        {
            PlayerEvents.ArrowsChanged += Show;
        }

        private void OnDisable()
        {
            PlayerEvents.ArrowsChanged -= Show;
        }

        private void Show(int fireballs)
        {
            int max = player != null && player.Bow != null ? player.Bow.MaxArrows : slots.Length;
            countText.text = $"{fireballs} / {max}";

            for (int i = 0; i < slots.Length; i++)
            {
                bool loaded = i < fireballs;
                slots[i].gameObject.SetActive(i < max);
                slots[i].color = loaded ? tileColor : emptyTileColor;
                if (icons[i] != null)
                {
                    icons[i].color = loaded ? loadedColor : emptyColor;
                }
            }
        }
    }
}
