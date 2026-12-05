using UnityEngine;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>
    /// The Character Select page: one card per character, each showing its 3D model (a preview camera's texture).
    /// The Preview Stage (the camera and the models) is on only while the page is open, so it doesn't render for nothing.
    /// Clicking a card selects it: the others are tinted darker. Confirm saves the selected character in the
    /// selected profile (SaveSystem) and goes back to Level Select. Back (ESC) leaves without saving.
    /// Opens on the profile's saved character.
    /// </summary>
    public class CharacterSelectMenu : MonoBehaviour
    {
        [Tooltip(
            "The character cards, in the Player's character order (0 = Unity-Chan, 1 = Misaki, 2 = UTC)."
        )]
        [SerializeField]
        private Button[] cards;

        [SerializeField]
        private Button confirmButton;

        [Tooltip("The preview camera and the character models.")]
        [SerializeField]
        private GameObject previewStage;

        [Tooltip("Tint of the cards that are not selected.")]
        [SerializeField]
        private Color unselectedTint = new(0.84f, 0.8f, 0.75f, 1f);

        private int selected;

        // Buttons live and die with this panel, so listeners are never removed.
        private void Awake()
        {
            if (cards == null || cards.Length == 0)
            {
                throw new System.NullReferenceException("Character Select Menu has no cards");
            }

            if (confirmButton == null)
            {
                throw new System.NullReferenceException(
                    "Character Select Menu has no Confirm Button"
                );
            }

            if (previewStage == null)
            {
                throw new System.NullReferenceException(
                    "Character Select Menu has no Preview Stage"
                );
            }

            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] == null)
                {
                    throw new System.NullReferenceException(
                        "Character Select Menu has an empty card"
                    );
                }

                int index = i;
                cards[i].onClick.AddListener(() => Select(index));
            }

            confirmButton.onClick.AddListener(Confirm);
        }

        private void OnEnable() // opens on the saved character
        {
            previewStage.SetActive(true);
            // clamped like PlayerAnimator: a save may hold a character that was removed since
            Select(
                Mathf.Clamp(
                    SaveSystem.Load(SaveSystem.SelectedProfile).character,
                    0,
                    cards.Length - 1
                )
            );
        }

        private void OnDisable()
        {
            if (previewStage != null) // already destroyed when the scene unloads
            {
                previewStage.SetActive(false);
            }
        }

        private void Select(int index)
        {
            selected = index;
            for (int i = 0; i < cards.Length; i++)
            {
                if (i == selected)
                {
                    cards[i].image.color = Color.white;
                }
                else
                {
                    cards[i].image.color = unselectedTint;
                }
            }
        }

        private void Confirm() // save, then back to Level Select
        {
            int profile = SaveSystem.SelectedProfile;
            SaveSystem.Profile save = SaveSystem.Load(profile);
            save.character = selected;
            SaveSystem.Save(profile, save);
            MenuEvents.RaiseBackRequested();
        }
    }
}
