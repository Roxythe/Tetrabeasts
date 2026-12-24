using UnityEngine;
using UnityEngine.UI;

// Shared by the animation gallery and the live reward panels.
public sealed class VictoryFlightPreview : MonoBehaviour
{
    static readonly int SmokeTime = Shader.PropertyToID("_SmokeTime");
    [SerializeField] Texture2D[] pages;
    [SerializeField] int[] leftChoices, rightChoices;
    [SerializeField] GameObject victoryBoardPrefab;
    // Presentation rolls must not change the run's random sequence.
    readonly System.Random random = new System.Random();
    [SerializeField] RawImage left, right, mist;
    [SerializeField, Range(0, 24)] float bobHeight = 10;
    [SerializeField, Range(0, 1)] float flapVolume = .28f;
    [SerializeField] AudioClip[] wingSounds, upstrokeSounds;
    [System.Serializable]
    struct Call
    {
        [Range(1, 6)] public int flight;
        [Tooltip("Frame of the gesture at 24 fps, counted from zero.")]
        [Range(0, 240)] public int frame;
        [Tooltip("Interchangeable recordings of the same call, of similar length.")]
        public AudioClip[] takes;
    }

    [SerializeField, Range(0, 1)] float voiceVolume = .18f;
    [Tooltip("How often a gesture is voiced, so each loop sounds different.")]
    [SerializeField, Range(0, 1)] float callChance = .65f;
    [SerializeField] Call[] goblinCalls;
    Vector2 leftOrigin, rightOrigin;
    AudioSource leftAudio, rightAudio;
    AudioSource leftVoice, rightVoice;
    float nextFlap;
    // Last wing direction heard per goblin: 1 down, -1 up, 0 at rest.
    int leftStroke, rightStroke;
    AudioClip lastWing, lastUpstroke;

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
    Material smoke;
    float flightTime, elapsed;

    void Awake()
    {
        if (victoryBoardPrefab)
        {
            var board = Instantiate(victoryBoardPrefab, transform, false);
            board.transform.SetSiblingIndex(mist.transform.GetSiblingIndex() + 1);
        }
        if (pages != null && pages.Length > 0) Initialize();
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
        leftStroke = rightStroke = 0;
        nextFlap = 0;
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
            if (call.takes == null || call.takes.Length == 0) continue;
            bool isLeft = call.flight == leftFlight;
            if (!isLeft && call.flight != rightFlight) continue;
            // Start slightly before the gesture on either half of the ping-pong loop.
            // Test crossings so a skipped render frame cannot lose a call.
            float lead = call.takes[0].length * 10f;
            float forward = Mathf.Max(0, call.frame - lead);
            float backward = Mathf.Max(240, 480 - call.frame - lead);
            if (!Crossed(previous, forward) && !Crossed(previous, backward)) continue;
            var voice = isLeft ? leftVoice : rightVoice;
            if (voice.isPlaying || random.NextDouble() >= callChance) continue;
            voice.pitch = (isLeft ? 1.04f : .96f) * Vary(.96f, 1.04f);
            voice.volume = SettingsStore.LoadMaster() * SettingsStore.LoadSFX() * voiceVolume;
            voice.clip = PickClip(call.takes, voice.clip);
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
        ShowFrame(left, pages, leftFlight, frame, false);
        ShowFrame(right, pages, rightFlight, frame, true);
        Bob(left, leftOrigin, leftFlight, leftAudio, ref leftStroke);
        Bob(right, rightOrigin, rightFlight, rightAudio, ref rightStroke);
    }

    void Bob(RawImage actor, Vector2 origin, int flight, AudioSource source, ref int lastStroke)
    {
        // Sample between video frames for smooth motion, including the return trip.
        float frame = Mathf.PingPong(flightTime, 240f);
        var keys = WingExtremes[flight - 1];
        int end = 1;
        while (end < keys.Length - 1 && keys[end] < frame) end++;
        float t = Mathf.InverseLerp(keys[end - 1], keys[end], frame);
        float lift = (end & 1) == 1 ? t : 1 - t;
        actor.rectTransform.anchoredPosition = origin + Vector2.up * (bobHeight * Mathf.SmoothStep(-1, 1, lift));

        // A full beat on each downstroke, and a lighter breath of air on some upstrokes.
        int stroke = t <= 0 || t >= 1 ? 0 : ((end & 1) == 1) == (flightTime < 240f) ? 1 : -1;
        bool started = stroke != 0 && stroke != lastStroke;
        lastStroke = stroke;
        // Merge near-simultaneous beats.
        if (!started || elapsed < nextFlap) return;
        bool down = stroke > 0;
        var sounds = down ? wingSounds : upstrokeSounds;
        if (sounds == null || sounds.Length == 0) return;
        if (down) nextFlap = elapsed + .22f;
        else if (random.NextDouble() < .4) return;

        // Quick strokes sound harder and higher than slow glides.
        float effort = Mathf.InverseLerp(20, 6, keys[end] - keys[end - 1]);
        float strength = Mathf.Lerp(.6f, 1, effort) * Vary(.75f, 1) * (down ? 1 : .5f);
        ref AudioClip last = ref (down ? ref lastWing : ref lastUpstroke);
        last = PickClip(sounds, last);
        source.pitch = (actor == left ? 1.06f : .94f) * Mathf.Lerp(.92f, 1.06f, effort) * Vary(.95f, 1.05f);
        source.volume = SettingsStore.LoadMaster() * SettingsStore.LoadSFX() * flapVolume;
        // One-shots let the tail of the previous beat ring out.
        source.PlayOneShot(last, strength);
    }

    float Vary(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    AudioClip PickClip(AudioClip[] clips, AudioClip previous)
    {
        int index = random.Next(clips.Length);
        if (clips.Length > 1 && clips[index] == previous)
            index = (index + 1 + random.Next(clips.Length - 1)) % clips.Length;
        return clips[index];
    }

    internal static int Advance(ref float time)
    {
        time = Mathf.Repeat(time + Time.unscaledDeltaTime * 24f, 480f);
        int frame = (int)time;
        return frame <= 240 ? frame : 480 - frame;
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
