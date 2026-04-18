using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CupShuffleManager : MonoBehaviour
{
    [Header("Game Objects")]
    public List<GameObject> cups = new List<GameObject>();
    public GameObject ball;

    [Header("UI References")]
    public TextMeshProUGUI resultText;
    public Button playAgainButton;

    [Header("Shuffle Settings")]
    [Range(5, 10)] public int minSwaps = 5;
    [Range(5, 10)] public int maxSwaps = 10;
    public float baseSwapDuration = 0.5f;
    public float swapSpeedVariation = 0.15f;

    [Header("Cup Lift Settings")]
    public float liftHeight = 1.5f;
    public float liftDuration = 0.3f;
    public float revealHoldDuration = 2f;

    [Header("Audio (Optional)")]
    public AudioSource audioSource;
    public AudioClip swapSound;
    public AudioClip correctSound;
    public AudioClip wrongSound;

    [Header("Visual Theme")]
    public Color backgroundColor = new Color(0.14f, 0.20f, 0.27f, 1f);
    public Color ambientSkyColor = new Color(0.24f, 0.30f, 0.36f, 1f);
    public Color ambientEquatorColor = new Color(0.18f, 0.24f, 0.30f, 1f);
    public Color ambientGroundColor = new Color(0.11f, 0.13f, 0.17f, 1f);

    // ── Data Model ──────────────────────────────────────────────
    private int ballIndex;
    private Vector3[] originalCupPositions;
    private Quaternion[] originalCupRotations;
    private Vector3[] originalCupScales;
    private Vector3 resultTextOriginalScale = Vector3.one;
    private Color resultTextOriginalColor = Color.white;
    private Vector3 revealedBallAnchor;
    private bool inputEnabled = false;

    // ── Unity Lifecycle ─────────────────────────────────────────
    void Start()
    {
        Validation();
        ApplyVisualTheme();
        CacheOriginalPositions();
        SetupPlayAgainButton();
        SetupResultText();
        StartRound();
    }

    // ── Setup Helpers ────────────────────────────────────────────
    private void Validation()
    {
        if (cups == null || cups.Count != 3)
            Debug.LogError("[CupShuffleManager] Assign exactly 3 cup GameObjects in the Inspector.");
        if (ball == null)
            Debug.LogError("[CupShuffleManager] Assign the Ball GameObject in the Inspector.");
        if (resultText == null)
            Debug.LogWarning("[CupShuffleManager] ResultText UI reference is missing.");
        if (playAgainButton == null)
            Debug.LogWarning("[CupShuffleManager] PlayAgainButton reference is missing.");
    }

    private void CacheOriginalPositions()
    {
        originalCupPositions = new Vector3[cups.Count];
        originalCupRotations = new Quaternion[cups.Count];
        originalCupScales = new Vector3[cups.Count];

        for (int i = 0; i < cups.Count; i++)
        {
            originalCupPositions[i] = cups[i].transform.position;
            originalCupRotations[i] = cups[i].transform.rotation;
            originalCupScales[i] = cups[i].transform.localScale;
        }

        if (resultText != null)
        {
            resultTextOriginalScale = resultText.transform.localScale;
            resultTextOriginalColor = resultText.color;
        }

    }

    private void SetupPlayAgainButton()
    {
        if (playAgainButton != null)
        {
            // Resize button to a comfortable tap target
            RectTransform rt = playAgainButton.GetComponent<RectTransform>();
            if (rt != null) rt.sizeDelta = new Vector2(300f, 80f);

            // Resize button label text
            TextMeshProUGUI label = playAgainButton.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null) label.fontSize = 36f;

            playAgainButton.gameObject.SetActive(false);
            playAgainButton.onClick.AddListener(StartRound);
        }
    }

    private void SetupResultText()
    {
        if (resultText == null) return;

        RectTransform rt = resultText.GetComponent<RectTransform>();
        if (rt != null) rt.sizeDelta = new Vector2(900f, 80f);

        resultText.alignment = TextAlignmentOptions.Center;
        resultText.enableWordWrapping = false;
        resultText.overflowMode = TextOverflowModes.Overflow;
        resultText.outlineWidth = 0.22f;
        resultText.outlineColor = new Color(0f, 0f, 0f, 0.95f);
    }

    private void ApplyVisualTheme()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = backgroundColor;
        }

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = ambientSkyColor;
        RenderSettings.ambientEquatorColor = ambientEquatorColor;
        RenderSettings.ambientGroundColor = ambientGroundColor;
    }

    // ── Core Game Flow ───────────────────────────────────────────

    /// <summary>Resets positions, picks a random cup for the ball, and begins the round.</summary>
    public void StartRound()
    {
        inputEnabled = false;

        if (resultText != null)
        {
            resultText.text = "";
            resultText.color = resultTextOriginalColor;
            resultText.transform.localScale = resultTextOriginalScale;
        }

        if (playAgainButton != null) playAgainButton.gameObject.SetActive(false);

        // Restore cups to their original positions
        for (int i = 0; i < cups.Count; i++)
        {
            cups[i].transform.position = originalCupPositions[i];
            cups[i].transform.rotation = originalCupRotations[i];
            cups[i].transform.localScale = originalCupScales[i];
        }

        // Randomly place ball under one cup
        ballIndex = Random.Range(0, cups.Count);
        PlaceBallUnderCup(ballIndex);

        StartCoroutine(RoundSequence());
    }

    private IEnumerator RoundSequence()
    {
        yield return StartCoroutine(ShowBall());
        yield return StartCoroutine(ShuffleCups());
        inputEnabled = true;
    }

    // ── Ball Positioning ─────────────────────────────────────────
    private void PlaceBallUnderCup(int index)
    {
        if (ball == null) return;
        Vector3 cupPos = cups[index].transform.position;
        ball.transform.position = new Vector3(cupPos.x, cupPos.y, cupPos.z);
        ball.SetActive(false); // Hidden under cup
    }

    // ── Show Ball (Lift cup, reveal, lower) ──────────────────────

    /// <summary>Lifts the cup hiding the ball so the player can see it, then lowers it again.</summary>
    public IEnumerator ShowBall()
    {
        if (resultText != null) resultText.text = "Remember this cup!";

        GameObject targetCup = cups[ballIndex];
        ball.SetActive(true);

        yield return StartCoroutine(LiftCup(targetCup, liftHeight, liftDuration));
        yield return new WaitForSeconds(revealHoldDuration);
        yield return StartCoroutine(LowerCup(targetCup, liftDuration));

        ball.SetActive(false);

        if (resultText != null) resultText.text = "Watch carefully...";
    }

    // ── Shuffle ──────────────────────────────────────────────────

    /// <summary>Performs a series of sequential cup swaps. Ball index is updated after each swap.</summary>
    public IEnumerator ShuffleCups()
    {
        int totalSwaps = Random.Range(minSwaps, maxSwaps + 1);

        for (int s = 0; s < totalSwaps; s++)
        {
            // Pick two distinct cup indices
            int i = Random.Range(0, cups.Count);
            int j;
            do { j = Random.Range(0, cups.Count); } while (j == i);

            float duration = baseSwapDuration + Random.Range(-swapSpeedVariation, swapSpeedVariation);
            duration = Mathf.Max(0.2f, duration); // Clamp minimum

            PlaySound(swapSound);
            yield return StartCoroutine(SwapCups(i, j, duration));

            // ── CRITICAL: Keep ballIndex in sync with visual swap ──
            if (ballIndex == i)       ballIndex = j;
            else if (ballIndex == j)  ballIndex = i;

            yield return new WaitForSeconds(0.05f); // Brief pause between swaps
        }

        if (resultText != null) resultText.text = "Which cup is hiding the ball?";
    }

    // ── Swap Animation ───────────────────────────────────────────

    /// <summary>Smoothly swaps two cups by animating them along an arc path simultaneously.</summary>
    public IEnumerator SwapCups(int i, int j, float duration)
    {
        Transform cupA = cups[i].transform;
        Transform cupB = cups[j].transform;

        Vector3 startA = cupA.position;
        Vector3 startB = cupB.position;

        // Arc midpoints so cups visually cross over each other
        float arcHeight = 0.6f;
        Vector3 midA = (startA + startB) / 2f + Vector3.up * arcHeight;

        float elapsed = 0f;

        while (elapsed < duration)
        {
            float t = elapsed / duration;
            float easedT = EaseInOut(t);

            // Cup A travels: startA → midA → startB  (quadratic bezier)
            cupA.position = QuadraticBezier(startA, midA, startB, easedT);

            // Cup B travels the reverse arc (slightly lower to avoid overlap)
            Vector3 midB = (startA + startB) / 2f + Vector3.up * (arcHeight * 0.5f);
            cupB.position = QuadraticBezier(startB, midB, startA, easedT);

            // Keep ball glued to whichever cup is currently hiding it
            SyncBallToCup();

            elapsed += Time.deltaTime;
            yield return null;
        }

        // Snap to exact final positions
        cupA.position = startB;
        cupB.position = startA;
        SyncBallToCup();

        // Update the logical position list so future swaps use correct positions
        (cups[i], cups[j]) = (cups[j], cups[i]);
    }

    // ── Player Input ─────────────────────────────────────────────

    /// <summary>Called by each cup's CupClickHandler, passing the clicked GameObject.</summary>
    public void HandlePlayerChoice(GameObject clickedCup)
    {
        if (!inputEnabled) return;

        int index = cups.IndexOf(clickedCup);
        if (index == -1)
        {
            Debug.LogWarning("[CupShuffleManager] Clicked object is not in the cups list.");
            return;
        }

        inputEnabled = false;
        StartCoroutine(RevealResult(index));
    }

    // ── Reveal ───────────────────────────────────────────────────

    /// <summary>Lifts the chosen cup and shows the result message.</summary>
    public IEnumerator RevealResult(int chosenIndex)
    {
        GameObject chosenCup = cups[chosenIndex];
        bool isCorrect = (chosenIndex == ballIndex);

        // Always reveal ball position
        ball.SetActive(true);
        revealedBallAnchor = cups[ballIndex].transform.position;
        PositionBallForReveal(0f, false);

        yield return StartCoroutine(LiftCup(chosenCup, liftHeight, liftDuration));

        if (isCorrect)
        {
            PlaySound(correctSound);
            if (resultText != null) resultText.text = "Hooray, you got it! They drink! 🎉🥳🍻";
            yield return StartCoroutine(CrazyWinAnimation());
        }
        else
        {
            PlaySound(wrongSound);
            yield return StartCoroutine(LiftCup(cups[ballIndex], liftHeight, liftDuration));
            if (resultText != null) resultText.text = "Boo hoo, you drink! 😭🍺💀";
            yield return StartCoroutine(CrazyLoseAnimation(chosenIndex));
        }

        if (playAgainButton != null) playAgainButton.gameObject.SetActive(true);
    }

    // ── Crazy Result Animations ─────────────────────────────────
    private IEnumerator CrazyWinAnimation()
    {
        float duration = 2f;
        float elapsed = 0f;

        Vector3[] startPos = new Vector3[cups.Count];
        Quaternion[] startRot = new Quaternion[cups.Count];
        Vector3[] startScale = new Vector3[cups.Count];

        for (int i = 0; i < cups.Count; i++)
        {
            startPos[i] = cups[i].transform.position;
            startRot[i] = cups[i].transform.rotation;
            startScale[i] = cups[i].transform.localScale;
        }

        while (elapsed < duration)
        {
            float t = elapsed;

            // Party dance: cups hop, wiggle, and spin with offset phases.
            for (int i = 0; i < cups.Count; i++)
            {
                float phase = i * 1.7f;
                float hop = Mathf.Abs(Mathf.Sin(t * 11f + phase)) * 0.45f;
                float wiggle = Mathf.Sin(t * 16f + phase) * 0.25f;
                float spinZ = Mathf.Sin(t * 24f + phase) * 24f;
                float scalePulse = 1f + 0.12f * Mathf.Sin(t * 20f + phase);

                Transform cupT = cups[i].transform;
                cupT.position = startPos[i] + new Vector3(wiggle, hop, 0f);
                cupT.rotation = startRot[i] * Quaternion.Euler(0f, 0f, spinZ);
                cupT.localScale = startScale[i] * scalePulse;
            }

            if (resultText != null)
            {
                float hue = Mathf.Repeat(t * 1.2f, 1f);
                resultText.color = Color.HSVToRGB(hue, 0.9f, 1f);
                float textPulse = 1f + 0.18f * Mathf.Abs(Mathf.Sin(t * 12f));
                resultText.transform.localScale = resultTextOriginalScale * textPulse;
            }

            PositionBallForReveal(t, true);

            elapsed += Time.deltaTime;
            yield return null;
        }

        for (int i = 0; i < cups.Count; i++)
        {
            cups[i].transform.position = startPos[i];
            cups[i].transform.rotation = startRot[i];
            cups[i].transform.localScale = startScale[i];
        }

        if (resultText != null)
        {
            resultText.color = new Color(0.25f, 1f, 0.45f, 1f);
            resultText.transform.localScale = resultTextOriginalScale * 1.08f;
        }

        PositionBallForReveal(0f, false);
    }

    private IEnumerator CrazyLoseAnimation(int chosenIndex)
    {
        float duration = 1.8f;
        float elapsed = 0f;

        Vector3[] startPos = new Vector3[cups.Count];
        Quaternion[] startRot = new Quaternion[cups.Count];
        Vector3[] startScale = new Vector3[cups.Count];

        for (int i = 0; i < cups.Count; i++)
        {
            startPos[i] = cups[i].transform.position;
            startRot[i] = cups[i].transform.rotation;
            startScale[i] = cups[i].transform.localScale;
        }

        RectTransform textRect = resultText != null ? resultText.rectTransform : null;
        Vector2 textStartPos = textRect != null ? textRect.anchoredPosition : Vector2.zero;

        while (elapsed < duration)
        {
            float t = elapsed;
            float normalized = Mathf.Clamp01(elapsed / duration);

            // Lose style: selected cup wobbles in panic while others sway like a sad chorus.
            for (int i = 0; i < cups.Count; i++)
            {
                Transform cupT = cups[i].transform;

                if (i == chosenIndex)
                {
                    float shakeX = Mathf.Sin(t * 52f) * 0.12f * (1f - normalized * 0.35f);
                    float slump = -0.25f * normalized + Mathf.Sin(t * 14f) * 0.04f;
                    float panicSpin = Mathf.Sin(t * 46f) * 15f;
                    float panicScale = 1f - 0.22f * normalized;

                    cupT.position = startPos[i] + new Vector3(shakeX, slump, 0f);
                    cupT.rotation = startRot[i] * Quaternion.Euler(0f, 0f, panicSpin);
                    cupT.localScale = startScale[i] * panicScale;
                }
                else
                {
                    float swayX = Mathf.Sin(t * 7f + i) * 0.08f;
                    float swayY = Mathf.Sin(t * 5f + i) * 0.06f;
                    float tilt = Mathf.Sin(t * 9f + i) * 7f;

                    cupT.position = startPos[i] + new Vector3(swayX, swayY, 0f);
                    cupT.rotation = startRot[i] * Quaternion.Euler(0f, 0f, tilt);
                    cupT.localScale = startScale[i];
                }
            }

            if (resultText != null)
            {
                float redPulse = 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(t * 16f));
                resultText.color = new Color(1f, 0.2f * redPulse, 0.2f * redPulse, 1f);
                float textScale = 1f + 0.08f * Mathf.Sin(t * 20f);
                resultText.transform.localScale = resultTextOriginalScale * textScale;

                if (textRect != null)
                {
                    float jitterX = Mathf.Sin(t * 70f) * 10f;
                    float jitterY = Mathf.Cos(t * 53f) * 4f;
                    textRect.anchoredPosition = textStartPos + new Vector2(jitterX, jitterY);
                }
            }

            PositionBallForReveal(t, true);

            elapsed += Time.deltaTime;
            yield return null;
        }

        for (int i = 0; i < cups.Count; i++)
        {
            cups[i].transform.position = startPos[i];
            cups[i].transform.rotation = startRot[i];
            cups[i].transform.localScale = startScale[i];
        }

        if (resultText != null)
        {
            resultText.color = new Color(1f, 0.35f, 0.35f, 1f);
            resultText.transform.localScale = resultTextOriginalScale;
            if (textRect != null) textRect.anchoredPosition = textStartPos;
        }

        PositionBallForReveal(0f, false);
    }

    // ── Cup Lift / Lower Coroutines ───────────────────────────────
    private IEnumerator LiftCup(GameObject cup, float height, float duration)
    {
        Vector3 start = cup.transform.position;
        Vector3 end = start + Vector3.up * height;
        yield return StartCoroutine(MoveTo(cup.transform, start, end, duration));
    }

    private IEnumerator LowerCup(GameObject cup, float duration)
    {
        Vector3 start = cup.transform.position;
        Vector3 end = start - Vector3.up * liftHeight;
        yield return StartCoroutine(MoveTo(cup.transform, start, end, duration));
    }

    private IEnumerator MoveTo(Transform t, Vector3 from, Vector3 to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            t.position = Vector3.Lerp(from, to, EaseInOut(elapsed / duration));
            elapsed += Time.deltaTime;
            yield return null;
        }
        t.position = to;
    }

    // ── Utilities ────────────────────────────────────────────────
    private void SyncBallToCup()
    {
        if (ball == null || !ball.activeSelf) return;
        ball.transform.position = cups[ballIndex].transform.position;
    }

    private void PositionBallForReveal(float t, bool vibrate)
    {
        if (ball == null || !ball.activeSelf) return;

        float jitterX = vibrate ? Mathf.Sin(t * 50f) * 0.012f : 0f;
        ball.transform.position = revealedBallAnchor + new Vector3(jitterX, 0f, 0f);
    }

    private static float EaseInOut(float t)
    {
        return t * t * (3f - 2f * t); // Smoothstep
    }

    private static Vector3 QuadraticBezier(Vector3 p0, Vector3 p1, Vector3 p2, float t)
    {
        float u = 1f - t;
        return (u * u * p0) + (2f * u * t * p1) + (t * t * p2);
    }

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip);
    }
}
