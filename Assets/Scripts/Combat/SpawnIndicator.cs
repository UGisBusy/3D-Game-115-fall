using UnityEngine;

/// <summary>
/// Warning on the ground over a spawn area: semi-transparent red diagonal stripes covering the area's BoxCollider
/// footprint, scrolling and gently pulsing. EnemySpawner makes one per area and calls SetShown every frame;
/// it fades in and out, so overlapping warnings for the same area are one continuous indicator.
/// Decoration only (no collider, no shadows).
/// </summary>
public class SpawnIndicator : MonoBehaviour
{
    private const float GroundLift = 0.04f; // above the floor, against z-fighting

    private Material material;
    private Color baseColor;
    private float fadeTime;
    private float scrollSpeed;
    private float pulse;
    private float shown; // 0-1, the fade
    private bool target; // fading in (true) or out (false)
    private MeshRenderer meshRenderer;

    /// <summary>A flat quad under `parent` covering `area` on the ground, hidden until SetShown(true).</summary>
    public static SpawnIndicator Create(
        BoxCollider area,
        Material source,
        Transform parent,
        float stripeSize,
        float fadeTime,
        float scrollSpeed,
        float pulse
    )
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = $"Spawn Indicator ({area.name})";
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, true);

        // the box's bottom face, on the ground under it if there is any
        Transform box = area.transform;
        Vector3 size = Vector3.Scale(area.size, box.lossyScale);
        Vector3 top = box.TransformPoint(area.center + Vector3.up * area.size.y * 0.5f);
        Vector3 bottom = box.TransformPoint(area.center - Vector3.up * area.size.y * 0.5f);
        float groundY = bottom.y;
        if (
            Physics.Raycast(
                top + Vector3.up * 0.5f,
                Vector3.down,
                out RaycastHit hit,
                size.y + 3f,
                ~0,
                QueryTriggerInteraction.Ignore
            )
        )
            groundY = hit.point.y;

        Vector3 flatForward = Vector3.ProjectOnPlane(box.forward, Vector3.up);
        if (flatForward.sqrMagnitude < 0.0001f)
            flatForward = Vector3.forward;
        // the Quad faces -Z; 90 degrees about X turns it to face up
        go.transform.SetPositionAndRotation(
            new Vector3(bottom.x, groundY + GroundLift, bottom.z),
            Quaternion.LookRotation(flatForward) * Quaternion.Euler(90f, 0f, 0f)
        );
        go.transform.localScale = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.z), 1f);

        var indicator = go.AddComponent<SpawnIndicator>();
        indicator.meshRenderer = go.GetComponent<MeshRenderer>();
        indicator.meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        indicator.meshRenderer.receiveShadows = false;
        indicator.material = new Material(source);
        // stripes keep the same size whatever the area's size
        indicator.material.mainTextureScale = new Vector2(
            Mathf.Abs(size.x) / Mathf.Max(0.01f, stripeSize),
            Mathf.Abs(size.z) / Mathf.Max(0.01f, stripeSize)
        );
        indicator.meshRenderer.sharedMaterial = indicator.material;
        indicator.baseColor = indicator.material.color;
        indicator.fadeTime = Mathf.Max(0.01f, fadeTime);
        indicator.scrollSpeed = scrollSpeed;
        indicator.pulse = pulse;
        indicator.Apply();
        indicator.enabled = false;
        return indicator;
    }

    // Called every frame by EnemySpawner. Showing wakes it up; hiding lets Update fade it out, then sleep.
    public void SetShown(bool value)
    {
        target = value;
        if (value)
            enabled = true;
    }

    public void HideNow()
    {
        target = false;
        shown = 0f;
        Apply();
        enabled = false;
    }

    private void Update()
    {
        shown = Mathf.MoveTowards(shown, target ? 1f : 0f, Time.deltaTime / fadeTime);
        if (shown > 0f)
        {
            Vector2 offset = material.mainTextureOffset;
            offset.x = Mathf.Repeat(offset.x + scrollSpeed * Time.deltaTime, 1f);
            material.mainTextureOffset = offset;
        }
        Apply();

        if (shown <= 0f && !target)
            enabled = false;
    }

    private void Apply()
    {
        meshRenderer.enabled = shown > 0f;
        float beat = 1f - pulse * 0.5f * (1f + Mathf.Sin(Time.time * Mathf.PI * 2f * 2.5f)); // 2.5 pulses / sec
        Color c = baseColor;
        c.a = baseColor.a * shown * beat;
        material.color = c;
    }

    private void OnDestroy()
    {
        if (material != null)
            Destroy(material);
    }
}
