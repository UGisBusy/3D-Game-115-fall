using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The results board on the Complete Screen (a score card in the style of Cuphead's),
/// drawn straight on the Complete window: brown labels, red-brown values, colored grades.
/// One row per result (label, value, grade) and a star rating under them.
/// Play(results) runs the reveal:
///   1. the list shows with every value and grade empty and every star unlit
///   2. one row at a time: its value counts up, then its grade stamps in
///   3. the stars light one by one, as many as LevelRating.Stars gives
/// Skip() jumps to the end (LevelUIManager.SkipCompleteResults, Space).
/// The dots after each label are added at Play so they reach that row's value (the stars for the rating).
/// Runs on real time: the world is frozen (Time.timeScale 0) behind the Complete Screen.
/// </summary>
public class LevelResultsScreen : MonoBehaviour
{
    [System.Serializable]
    private class Row
    {
        [Tooltip("The result's name as set in the scene (e.g. TIME); dots are added after it.")]
        public TMP_Text label;
        public TMP_Text value;
        public TMP_Text grade;
    }

    [Tooltip("One per result, top to bottom, in the order the Level Manager gives its results.")]
    [SerializeField]
    private Row[] rows;

    [Header("Rating")]
    [Tooltip("The rating's name (e.g. RATING); dots are added after it up to the stars.")]
    [SerializeField]
    private TMP_Text ratingLabel;

    [Tooltip("Left to right.")]
    [SerializeField]
    private Image[] stars;

    [Header("Colors")]
    [Tooltip("Grade letter colors: A, B, C, D.")]
    [SerializeField]
    private Color[] gradeColors =
    {
        new(0.85f, 0.5f, 0f),
        new(0.2f, 0.5f, 0.15f),
        new(0.75f, 0.35f, 0.1f),
        new(0.55f, 0.2f, 0.15f),
    };

    [SerializeField]
    private Color starColor = new(0.95f, 0.62f, 0.05f);

    [SerializeField]
    private Color emptyStarColor = new(0.23f, 0.11f, 0.03f, 0.25f);

    [Header("Timing (seconds)")]
    [SerializeField]
    [Min(0f)]
    private float startDelay = 0.4f;

    [Tooltip("How long a value counts up from 0.")]
    [SerializeField]
    [Min(0.01f)]
    private float countDuration = 0.6f;

    [Tooltip("Wait between a value reaching its end and its grade showing.")]
    [SerializeField]
    [Min(0f)]
    private float gradeDelay = 0.15f;

    [Tooltip("Wait after a grade before the next row starts.")]
    [SerializeField]
    [Min(0f)]
    private float rowGap = 0.35f;

    [Tooltip("Wait between two stars lighting.")]
    [SerializeField]
    [Min(0.01f)]
    private float starInterval = 0.45f;

    [Tooltip("How long a grade or star takes to shrink from Pop Scale to its size.")]
    [SerializeField]
    [Min(0.01f)]
    private float popDuration = 0.25f;

    [SerializeField]
    [Min(1f)]
    private float popScale = 1.8f;

    [Header("Sounds (optional)")]
    [Tooltip(
        "Plays the sounds; it ignores the paused AudioListener so it is heard behind the frozen world."
    )]
    [SerializeField]
    private AudioSource audioSource;

    [Tooltip("When a grade stamps in.")]
    [SerializeField]
    private AudioClip gradeSound;

    [Tooltip("When a star lights.")]
    [SerializeField]
    private AudioClip starSound;

    private const float DotsGap = 10f; // between the last dot and the value / stars

    private string[] labelNames;
    private string ratingName;

    private LevelResult[] results = new LevelResult[0];
    private int starCount;
    private float time;
    private float totalTime;
    private bool playing;

    public bool IsPlaying => playing;

    private void Awake()
    {
        labelNames = new string[rows.Length];
        for (int i = 0; i < rows.Length; i++)
            labelNames[i] = rows[i].label.text;
        ratingName = ratingLabel != null ? ratingLabel.text : "";

        if (audioSource != null)
            audioSource.ignoreListenerPause = true;

        results = new LevelResult[0];
        Render(); // empty list until Play
    }

    public void Play(LevelResult[] results)
    {
        this.results = results;
        starCount = Mathf.Min(LevelRating.Stars(results), stars.Length);
        time = 0f;
        totalTime = starCount > 0 ? StarTime(starCount - 1) + popDuration : StarTime(0);
        playing = true;

        for (int i = 0; i < rows.Length; i++)
        {
            bool used = i < results.Length;
            rows[i].label.transform.parent.gameObject.SetActive(used);
            if (used)
                FillDots(
                    rows[i].label,
                    labelNames[i],
                    RightEdgeBefore(
                        rows[i].label,
                        rows[i].value,
                        results[i].Format(results[i].Value)
                    )
                );
        }

        if (ratingLabel != null && stars.Length > 0)
            FillDots(ratingLabel, ratingName, LeftEdgeOf(ratingLabel, stars));

        Render();
    }

    public void Skip()
    {
        if (!playing)
            return;
        time = totalTime;
        playing = false;
        Render();
    }

    private void Update()
    {
        if (!playing)
            return;

        float previous = time;
        time += Time.unscaledDeltaTime;
        PlaySounds(previous, time);
        Render();

        if (time >= totalTime)
            playing = false;
    }

    // ---------------- Timeline ----------------

    private float RowTime(int row) => startDelay + row * (countDuration + gradeDelay + rowGap);

    private float GradeTime(int row) => RowTime(row) + countDuration + gradeDelay;

    private float StarTime(int star) => RowTime(results.Length) + star * starInterval;

    private void Render()
    {
        for (int i = 0; i < rows.Length; i++)
        {
            Row row = rows[i];
            if (i >= results.Length) // before Play: the scene's sample values are cleared
            {
                row.value.text = "";
                row.grade.text = "";
                continue;
            }
            LevelResult result = results[i];

            float start = RowTime(i);
            if (time < start)
            {
                row.value.text = "";
            }
            else
            {
                float progress = Mathf.Clamp01((time - start) / countDuration);
                float eased = 1f - (1f - progress) * (1f - progress);
                row.value.text = result.Format(
                    progress >= 1f ? result.Value : result.Value * eased
                );
            }

            float gradeAt = GradeTime(i);
            bool graded = time >= gradeAt;
            row.grade.text = graded ? result.Grade.ToString() : "";
            row.grade.color = gradeColors[
                Mathf.Clamp((int)result.Grade, 0, gradeColors.Length - 1)
            ];
            row.grade.transform.localScale = Vector3.one * (graded ? Pop(time - gradeAt) : 1f);
        }

        for (int k = 0; k < stars.Length; k++)
        {
            float litAt = StarTime(k);
            bool lit = k < starCount && time >= litAt;
            stars[k].color = lit ? starColor : emptyStarColor;
            stars[k].transform.localScale = Vector3.one * (lit ? Pop(time - litAt) : 1f);
        }
    }

    // Pop Scale at 0, back to 1 after popDuration.
    private float Pop(float since)
    {
        float t = Mathf.Clamp01(since / popDuration);
        return Mathf.Lerp(popScale, 1f, 1f - (1f - t) * (1f - t) * (1f - t));
    }

    private void PlaySounds(float from, float to)
    {
        if (audioSource == null)
            return;

        for (int i = 0; i < results.Length; i++)
            if (gradeSound != null && Crossed(GradeTime(i), from, to))
                audioSource.PlayOneShot(gradeSound);

        for (int k = 0; k < starCount; k++)
            if (starSound != null && Crossed(StarTime(k), from, to))
                audioSource.PlayOneShot(starSound);
    }

    private static bool Crossed(float at, float from, float to) => from < at && at <= to;

    // ---------------- Dots ----------------

    // label = name + as many dots as fit before x (in the label's own space).
    private static void FillDots(TMP_Text label, string name, float x)
    {
        float width = x - label.rectTransform.rect.xMin - DotsGap;
        string text = name + " ";
        for (int i = 0; i < 200 && label.GetPreferredValues(text + ".").x <= width; i++)
            text += ".";
        label.text = text;
    }

    // Where a right-aligned value's text starts, once it shows finalText, in label's space.
    private static float RightEdgeBefore(TMP_Text label, TMP_Text value, string finalText)
    {
        var corners = new Vector3[4];
        value.rectTransform.GetWorldCorners(corners);
        float right = label.rectTransform.InverseTransformPoint(corners[2]).x;
        return right - value.GetPreferredValues(finalText).x;
    }

    // The left edge of the leftmost star, in label's space.
    private static float LeftEdgeOf(TMP_Text label, Image[] images)
    {
        var corners = new Vector3[4];
        float left = float.MaxValue;
        foreach (Image image in images)
        {
            image.rectTransform.GetWorldCorners(corners);
            left = Mathf.Min(left, label.rectTransform.InverseTransformPoint(corners[0]).x);
        }
        return left;
    }
}
