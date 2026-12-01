using UnityEngine;

namespace UISystem
{
    /// <summary>
    /// Menu background: one skybox behind every menu page, slowly turning so the sky drifts, seen with the camera
    /// tilted up a little. The camera must clear with Skybox; the menu canvas draws over it.
    /// The sky is turned on a runtime copy of its material, so the level's skybox material is never changed.
    /// </summary>
    public class MenuSkybox : MonoBehaviour
    {
        [SerializeField]
        private Material sky;

        [Tooltip("How fast the sky turns (degrees per second). Negative turns the other way.")]
        [SerializeField]
        private float degreesPerSecond = 1.5f;

        [Tooltip("The camera that draws the sky behind the menu. Empty = the Main Camera.")]
        [SerializeField]
        private Camera skyCamera;

        [Tooltip("How far the camera looks up from the horizon (degrees).")]
        [SerializeField]
        [Range(0f, 89f)]
        private float cameraTilt = 10f;

        private Material copy;
        private float angle;

        private void Start()
        {
            if (sky == null)
                return;
            copy = new Material(sky) { name = sky.name + " (menu)" };
            RenderSettings.skybox = copy;
        }

        private void Update()
        {
            if (skyCamera == null)
                skyCamera = Camera.main;
            if (skyCamera != null)
                skyCamera.transform.rotation = Quaternion.Euler(
                    -cameraTilt,
                    skyCamera.transform.eulerAngles.y,
                    0f
                );

            if (copy == null)
                return;
            angle = Mathf.Repeat(angle + degreesPerSecond * Time.unscaledDeltaTime, 360f);
            if (copy.HasProperty("_Rotation"))
                copy.SetFloat("_Rotation", angle);
        }

        private void OnDestroy()
        {
            if (copy != null)
                Destroy(copy);
        }
    }
}
