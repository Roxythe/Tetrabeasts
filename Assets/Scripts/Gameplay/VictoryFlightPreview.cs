using UnityEngine;
using UnityEngine.UI;

// Shared by the animation gallery and the live reward panels.
public sealed class VictoryFlightPreview : MonoBehaviour
{
    static readonly int SmokeTime = Shader.PropertyToID("_SmokeTime");
    // Painted flights. Only the test gallery supplies them, so they stay out of builds.
    [SerializeField] Texture2D[] pages;
    [SerializeField] int[] leftChoices, rightChoices;
    [SerializeField] GameObject victoryBoardPrefab;
    // Presentation rolls must not change the run's random sequence.
    readonly System.Random random = new System.Random();
    [SerializeField] RawImage left, right, mist;
    [SerializeField, Range(0, 24)] float bobHeight = 10;
    [SerializeField, Range(0, 1)] float flapVolume = .24f;
    [SerializeField] AudioClip[] wingSounds;
    [System.Serializable]
    struct Call
    {
        [Range(1, 6)] public int flight;
        [Tooltip("First and last frame of the gesture at 24 fps, counted from zero.")]
        [Range(0, 240)] public int start, end;
        public AudioClip clip;
    }

    [SerializeField, Range(0, 1)] float voiceVolume = .155f;
    [SerializeField] Call[] goblinCalls;
    Vector2 leftOrigin, rightOrigin;
    AudioSource leftAudio, rightAudio;
    AudioSource leftVoice, rightVoice;
    bool leftRising, rightRising;

    // Alternating wing highs and lows measured from the six 24 fps flights.
    // The third flight holds its opening pose before the first full stroke.
    static readonly int[][] WingExtremes =
    {
        new[] { 0, 10, 21, 31, 43, 54, 68, 77, 83, 89, 101, 109, 122, 132, 144, 157, 173, 181, 200, 207, 220, 228, 240 },
        new[] { 0, 9, 21, 31, 43, 54, 67, 79, 91, 103, 114, 128, 142, 152, 161, 166, 173, 183, 190, 206, 216, 227, 240 },
        new[] { 18, 24, 32, 38, 46, 53, 59, 69, 79, 87, 94, 100, 117, 125, 133, 139, 148, 153, 160, 169, 174, 181, 187, 192, 197, 204, 212, 227, 233 },
        new[] { 0, 9, 22, 32, 46, 55, 70, 80, 95, 105, 119, 129, 144, 154, 168, 178, 193, 202, 217, 226, 240 },
        new[] { 0, 10, 21, 35, 49, 57, 72, 80, 95, 103, 120, 127, 139, 151, 164, 175, 197, 206, 219, 228, 240 },
        new[] { 0, 7, 20, 30, 44, 54, 68, 80, 94, 105, 118, 128, 142, 153, 166, 177, 190, 201, 214, 225, 240 },
    };
    int leftFlight, rightFlight;
    // Pixel sheets hold one flight each: 121 frames at 12 fps, 11 per row. 292 pixels span the
    // 544 unit actor, which gives them the same pixel size as the victory board's artwork.
    const int PixelColumns = 11;
    [SerializeField] Texture2D[] pixelSheets;
    bool HasPainted => pages != null && pages.Length > 0;
    bool HasPixels => pixelSheets != null && pixelSheets.Length > 0;
    Material smoke;
    float flightTime, elapsed;

    void Awake()
    {
        if (victoryBoardPrefab)
        {
            var board = Instantiate(victoryBoardPrefab, transform, false);
            board.transform.SetSiblingIndex(mist.transform.GetSiblingIndex() + 1);
        }
        if (HasPainted || HasPixels) Initialize();
    }

    // The gallery supplies its shared flight sheets when it builds the preview.
    public void Configure(Texture2D[] sheets, int[] leftPool, int[] rightPool)
    {
        pages = sheets;
        leftChoices = leftPool;
        rightChoices = rightPool;
        if (!smoke) Initialize();
        PickFlights();
    }

    // Swaps the painted goblins for the pixel ones; null brings the painted ones back, where there are any.
    // Flights, sounds and timing stay the same.
    public void UsePixelArt(Texture2D[] sheets, Material material)
    {
        if (sheets == null && !HasPainted) return;
        pixelSheets = sheets;
        left.material = right.material = sheets != null ? material : null;
        if (smoke) Draw(FrameAt(flightTime));
    }

    void Initialize()
    {
        leftOrigin = left.rectTransform.anchoredPosition;
        rightOrigin = right.rectTransform.anchoredPosition;
        leftAudio = ActorSource(left, -.32f);
        rightAudio = ActorSource(right, .32f);
        leftVoice = ActorSource(left, -.42f);
        rightVoice = ActorSource(right, .42f);
        smoke = new Material(mist.material);
        mist.material = smoke;
    }

    static AudioSource ActorSource(RawImage actor, float pan)
    {
        var source = actor.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0;
        source.panStereo = pan;
        return source;
    }

    void OnDisable()
    {
        if (!smoke) return;
        left.rectTransform.anchoredPosition = leftOrigin;
        right.rectTransform.anchoredPosition = rightOrigin;
        StopSounds();
    }

    void StopSounds()
    {
        leftAudio.Stop();
        rightAudio.Stop();
        leftVoice.Stop();
        rightVoice.Stop();
    }

    void OnEnable()
    {
        if (smoke) PickFlights();
    }

    public void PickFlights()
    {
        StopSounds();
        leftRising = rightRising = false;
        leftFlight = leftChoices[random.Next(leftChoices.Length)];
        rightFlight = rightChoices[random.Next(rightChoices.Length)];
        flightTime = 0;
        Draw(0);
    }

    void Update()
    {
        if (!smoke) return;
        elapsed += Time.unscaledDeltaTime;
        smoke.SetFloat(SmokeTime, elapsed);
        float previous = flightTime;
        Draw(Advance(ref flightTime));
        if (goblinCalls == null || voiceVolume <= 0) return;
        foreach (var call in goblinCalls)
        {
            if (!call.clip) continue;
            bool isLeft = call.flight == leftFlight;
            if (!isLeft && call.flight != rightFlight) continue;
            // Start with the gesture, which begins at its last frame on the return trip.
            // Test crossings so a skipped render frame cannot lose a call.
            if (!Crossed(previous, call.start) && !Crossed(previous, 480 - call.end)) continue;
            var voice = isLeft ? leftVoice : rightVoice;
            if (voice.isPlaying) continue;
            voice.pitch = isLeft ? 1.04f : .96f;
            voice.volume = SettingsStore.LoadMaster() * SettingsStore.LoadSFX() * voiceVolume;
            voice.clip = call.clip;
            voice.Play();
        }
    }

    bool Crossed(float previous, float cue)
    {
        return previous <= flightTime ? previous <= cue && cue < flightTime
                                      : previous <= cue || cue < flightTime;
    }

    void Draw(int frame)
    {
        if (HasPixels)
        {
            ShowPixelFrame(left, pixelSheets, leftFlight, frame, false);
            ShowPixelFrame(right, pixelSheets, rightFlight, frame, true);
        }
        else
        {
            ShowFrame(left, pages, leftFlight, frame, false);
            ShowFrame(right, pages, rightFlight, frame, true);
        }
        Bob(left, leftOrigin, leftFlight, leftAudio, ref leftRising);
        Bob(right, rightOrigin, rightFlight, rightAudio, ref rightRising);
    }

    void Bob(RawImage actor, Vector2 origin, int flight, AudioSource source, ref bool rising)
    {
        // Sample between video frames for smooth motion, including the return trip.
        float frame = Mathf.PingPong(flightTime, 240f);
        var keys = WingExtremes[flight - 1];
        int end = 1;
        while (end < keys.Length - 1 && keys[end] < frame) end++;
        float t = Mathf.InverseLerp(keys[end - 1], keys[end], frame);
        float lift = (end & 1) == 1 ? t : 1 - t;
        actor.rectTransform.anchoredPosition = origin + Vector2.up * (bobHeight * Mathf.SmoothStep(-1, 1, lift));

        // One soft swish per downstroke. The wings linger at the top and sweep hardest
        // past halfway, so start just ahead of that to land the swish on the sweep.
        bool forward = flightTime < 240f;
        float progress = forward ? t : 1 - t;
        bool downstroke = ((end & 1) == 1) == forward && progress >= .4f && progress < 1;
        bool trigger = downstroke && !rising;
        rising = downstroke;
        if (!trigger || wingSounds == null || wingSounds.Length == 0) return;
        source.pitch = .94f + .12f * (float)random.NextDouble();
        source.volume = SettingsStore.LoadMaster() * SettingsStore.LoadSFX() * flapVolume;
        source.clip = wingSounds[random.Next(wingSounds.Length)];
        source.Play();
    }

    internal static int Advance(ref float time)
    {
        time = Mathf.Repeat(time + Time.unscaledDeltaTime * 24f, 480f);
        return FrameAt(time);
    }

    static int FrameAt(float time)
    {
        int frame = (int)time;
        return frame <= 240 ? frame : 480 - frame;
    }

    internal static void ShowPixelFrame(RawImage target, Texture2D[] sheets, int flight, int frame, bool mirror)
    {
        const float step = 1f / PixelColumns;
        int cell = frame / 2;
        float u = cell % PixelColumns * step;
        target.texture = sheets[flight - 1];
        target.uvRect = new Rect(mirror ? u + step : u, (PixelColumns - 1 - cell / PixelColumns) * step, mirror ? -step : step, step);
    }

    internal static void ShowFrame(RawImage target, Texture2D[] sheets, int flight, int frame, bool mirror)
    {
        // Mirror within the selected cell, keeping the sheet's playback order.
        int cell = frame % 64;
        float u = (cell % 8) / 8f;
        target.texture = sheets[(flight - 1) * 4 + frame / 64];
        target.uvRect = new Rect(mirror ? u + .125f : u, (7 - cell / 8) / 8f, mirror ? -.125f : .125f, .125f);
    }

    void OnDestroy()
    {
        if (smoke) Destroy(smoke);
    }
}
