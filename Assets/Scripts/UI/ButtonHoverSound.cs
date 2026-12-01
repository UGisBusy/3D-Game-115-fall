using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>
    /// Plays a short click when the pointer moves onto the button (hover only; pressing makes no sound).
    /// Plays even while the game is paused (Time.timeScale 0, AudioListener paused): menus show exactly then.
    /// One shared 2D AudioSource serves every button.
    /// </summary>
    [RequireComponent(typeof(Selectable))]
    public class ButtonHoverSound : MonoBehaviour, IPointerEnterHandler
    {
        [SerializeField]
        private AudioClip hoverClip;

        [SerializeField]
        [Range(0f, 1f)]
        private float volume = 0.3f;

        private static AudioSource source;
        private Selectable selectable;

        private void Awake() => selectable = GetComponent<Selectable>();

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (hoverClip == null || !selectable.IsInteractable())
                return;
            GetSource().PlayOneShot(hoverClip, volume);
        }

        private static AudioSource GetSource()
        {
            if (source != null)
                return source;
            var go = new GameObject("UI Sound");
            DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // 2D
            source.ignoreListenerPause = true; // menus play over the paused game
            return source;
        }
    }
}
