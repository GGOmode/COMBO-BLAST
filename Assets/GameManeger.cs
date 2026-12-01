using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;

public enum GameState { Title, Ready, Playing, Paused, StageClear, GameOver }

// ゲーム全体の進行役。
// ステージ生成、残機、スコア、パワーアップ、演出(色・揺れ・ヒットストップ・音)、UIをまとめて管理する。
// シーンを直接いじらなくても動くように、必要なものはStartでスクリプトから作る。
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }
    static bool skipTitle; // リトライ時はタイトルを飛ばす

    [Header("UI")]
    public TextMeshProUGUI scoreText; // スコアを表示するテキスト(シーンで設定済み)

    [Header("ルール")]
    public int startLives = 3;
    public float baseBallSpeed = 10f;
    public float maxRampSpeed = 5f;      // ステージ中に上がる速度の上限
    [Range(0f, 1f)] public float powerUpChance = 0.15f;

    [Header("状態(確認用)")]
    public int score = 0;
    public int combo = 0;
    public int lives = 3;
    public int stageIndex = 0;

    public GameState State { get; private set; }
    public Controller Paddle { get; private set; }
    public bool PierceActive { get { return pierceTimer > 0f; } }
    public float CurrentBallSpeed
    {
        get
        {
            return shotSpeed;
        }
    }

    // ---- ステージ定義は Arena.cs(円形アリーナ)にある ----
    public static readonly string[] StageNames = Arena.StageNames;
    const int BallLayer = 2; // Ignore Raycast レイヤーをボール専用に使う
    public static readonly string[][] Stages = Arena.Stages;
    public static readonly Vector3 BlockScale = new Vector3(1.4f, Arena.BlockHeight, Arena.BlockDepth);

    // ステージ文字列の1文字をブロックの種類に変換する。空きならfalse
    public static bool ParseCell(char ch, out BlockType type, out int hp, out bool item)
    {
        type = BlockType.Normal;
        hp = 1;
        item = false;
        if (ch == '.' || ch == ' ') return false;
        if (ch == 'X') type = BlockType.Explosive;
        else if (ch == '#') type = BlockType.Metal;
        else if (ch == '?') item = true;
        else hp = Mathf.Clamp(ch - '0', 1, 3);
        return true;
    }

    // ---- 色(1より大きい値でBloomが光る) ----
    public static readonly Color ColHp1 = new Color(0.1f, 1.6f, 2.4f);
    public static readonly Color ColHp2 = new Color(2.4f, 0.2f, 1.8f);
    public static readonly Color ColHp3 = new Color(2.6f, 1.0f, 0.1f);
    public static readonly Color ColItem = new Color(2.6f, 2.0f, 0.3f);
    public static readonly Color ColBomb = new Color(3.0f, 0.25f, 0.15f);
    public static readonly Color ColMetal = new Color(0.35f, 0.38f, 0.45f);
    public static readonly Color ColBall = new Color(2.2f, 2.2f, 2.2f);
    public static readonly Color ColBallPierce = new Color(3.0f, 0.4f, 2.6f);
    public static readonly Color ColPaddle = new Color(0.2f, 2.2f, 1.2f);
    public static readonly Color ColWall = new Color(0.25f, 0.6f, 1.6f);
    public static readonly Color ColDanger = new Color(2.0f, 0.1f, 0.2f);
    public static readonly Color ColFloor = new Color(0.025f, 0.02f, 0.06f);
    public static readonly Color ColGrid = new Color(0.3f, 0.1f, 0.8f);

    // ---- 内部 ----
    GameObject ballTemplate, blockTemplate;

    // エディタでシーンに置いたステージ(メニュー「Blockout」から配置)
    struct PlacedBlock
    {
        public Vector3 position, scale;
        public Quaternion rotation;
        public BlockType type;
        public int hp;
        public bool item;
    }
    List<PlacedBlock> sceneLayout;

    // ボス
    Boss boss;

    // 連射・視点・ブロック復活
    [Header("連射")]
    public float shotSpeed = 15f;
    public float fireInterval = 0.12f;
    public float ballSize = 0.5f;
    public int maxShots = 40;
    public float blockRespawnSeconds = 9f;
    public bool followCamera = true; // true: パドルの後ろから見る視点 / false: 上から見下ろす視点
    float fireCooldown, tripleTimer, invulnTimer, comboTimer, camHeight = 3.6f;
    int stageGeneration;
    Vector3 camPos;
    Quaternion camRot;
    bool camInit;
    public float EnemyTimeScale { get { return slowTimer > 0f ? 0.5f : 1f; } }
    readonly List<Bullet> bullets = new List<Bullet>();
    RectTransform bossBarFill;
    GameObject bossBarRoot;
    TextMeshProUGUI bossNameText;
    float bossBarShown;
    int sceneLayoutStage = -1;
    Camera cam;
    readonly List<BallLauncher> balls = new List<BallLauncher>();
    readonly List<Block> blocks = new List<Block>();
    readonly List<PowerUp> powerUps = new List<PowerUp>();
    int breakableLeft, brokenThisStage, highScore, maxCombo;

    // ハイスコアランキング
    GameObject rankPanel;
    TextMeshProUGUI rankText;
    bool enteringName, showingRanking, gameCleared;

    // 必殺技 COMBO BLAST(コンボでゲージが溜まる)
    float blastGauge;
    GameObject gaugeRoot;
    RectTransform gaugeFill;
    Image gaugeFillImage;
    TextMeshProUGUI gaugeText;

    // 面ごとの評価用
    float stageTime;
    int stageDamage, stageMaxCombo;
    readonly List<string> stageRanks = new List<string>();
    string entryName = "";
    int newRank = -1;
    float wideTimer, pierceTimer, slowTimer;
    float paddleBaseWidth = 2f, paddleSquash;
    float shakeTime, shakeDuration, shakePower;
    float stateTimer;
    bool hitStopping;

    Material baseMat, trailMat, bombMat;
    Material floorMat, gridMat, rimMat;
    GameObject themeRoot;
    readonly Dictionary<Color, Material> matCache = new Dictionary<Color, Material>();
    ChromaticAberration chroma;
    float chromaPulse;

    TextMeshProUGUI livesText, stageText, centerText, subText, comboText, powerText;
    float comboTextTimer;

    AudioSource[] sfx;
    int sfxIndex;
    AudioClip sPaddle, sHit, sBreak, sMetal, sWall, sPower, sMiss, sClear, sExplode, sLaunch;

    // =========================================================
    // PR動画用の自動プレイ(起動オプション -prdemo <保存先フォルダ> のときだけ)
    public static bool Demo { get; private set; }
    public static string DemoDir { get; private set; }
    [HideInInspector] public bool demoFire;

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-prdemo")
            {
                Demo = true;
                DemoDir = i + 1 < args.Length ? args[i + 1] : "PRFrames";
            }
        }
        if (Demo) skipTitle = false;
    }

    // ---- 自動プレイから呼ぶ操作 ----
    public Boss CurrentBoss { get { return boss; } }
    public int StageIndex { get { return stageIndex; } }
    public void DemoStart() { if (State == GameState.Title) EnterReady(null); }
    public void DemoLaunch() { if (State == GameState.Ready) Launch(); }
    public void DemoFillGauge() { blastGauge = 1f; }
    public void DemoBlast() { if (State == GameState.Playing) FireComboBlast(); }

    void Start()
    {
        cam = Camera.main;


        Paddle = FindFirstObjectByType<Controller>();
        if (Paddle != null) paddleBaseWidth = Paddle.transform.localScale.x;

        SetupTemplates();
        SetupLook();
        SetupAudio();
        SetupUI();

        lives = Difficulty.Lives;
        highScore = Ranking.Best();
        if (Demo) gameObject.AddComponent<DemoDirector>();
        UpdateHud();

        BuildStage(stageIndex);
        if (skipTitle) EnterReady(null);
        else EnterTitle();
    }

    // シーンに置いてあるボールとブロックをお手本としてコピーし、元は消す
    void SetupTemplates()
    {
        // エディタ配置メニューが置いたボスの目印は、プレイ中は消す
        GameObject preview = GameObject.Find("BossPreview");
        if (preview != null) Destroy(preview);

        BallLauncher sceneBall = FindFirstObjectByType<BallLauncher>();
        if (sceneBall != null)
        {
            sceneBall.gameObject.SetActive(false);
            ballTemplate = Instantiate(sceneBall.gameObject);
            ballTemplate.name = "BallTemplate";
            Destroy(sceneBall.gameObject);
        }

        Block[] sceneBlocks = FindObjectsByType<Block>(FindObjectsSortMode.None);

        // StageLayout があれば、シーンに置いたブロックをそのステージの配置として覚える
        StageLayout layout = FindFirstObjectByType<StageLayout>();
        if (layout != null && layout.formatVersion < StageLayout.CurrentFormat)
        {
            Debug.LogWarning("[COMBO BLAST] シーンのステージ配置は円形アリーナより前のものなので使いません。メニュー「Blockout > ステージをシーンに配置」で置き直してください。");
            layout = null;
        }
        if (layout != null && sceneBlocks.Length > 0)
        {
            sceneLayout = new List<PlacedBlock>();
            sceneLayoutStage = Mathf.Clamp(layout.stageNumber, 1, Stages.Length) - 1;
            foreach (Block b in sceneBlocks)
            {
                PlacedBlock pb = new PlacedBlock();
                pb.position = b.transform.position;
                pb.rotation = b.transform.rotation;
                pb.scale = b.transform.lossyScale;
                pb.type = b.type;
                pb.hp = b.hp;
                pb.item = b.dropsItem;
                sceneLayout.Add(pb);
            }
            if (layout.startFromThisStage) stageIndex = sceneLayoutStage;

        }
        if (sceneBlocks.Length > 0)
        {
            Renderer r = sceneBlocks[0].GetComponent<Renderer>();
            if (r != null) baseMat = r.sharedMaterial;
            sceneBlocks[0].gameObject.SetActive(false);
            blockTemplate = Instantiate(sceneBlocks[0].gameObject);
            blockTemplate.name = "BlockTemplate";
            blockTemplate.transform.SetParent(null, false);
            blockTemplate.transform.localScale = BlockScale;
            foreach (Block b in sceneBlocks) Destroy(b.gameObject);
        }
        if (blockTemplate == null)
        {
            // シーンにブロックが1つも無いときは立方体からお手本を作る
            blockTemplate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blockTemplate.SetActive(false);
            blockTemplate.AddComponent<Block>();
            blockTemplate.name = "BlockTemplate";
            blockTemplate.transform.localScale = BlockScale;
        }
        if (baseMat == null && Paddle != null) baseMat = Paddle.GetComponent<Renderer>().sharedMaterial;

        // ボール同士はぶつからない(連射しても詰まらない)
        Physics.IgnoreLayerCollision(BallLayer, BallLayer, true);
        if (ballTemplate != null)
        {
            ballTemplate.transform.localScale = Vector3.one * ballSize;
            ballTemplate.layer = BallLayer;
            // 光の尾
            TrailRenderer tr = ballTemplate.GetComponent<TrailRenderer>();
            if (tr == null) tr = ballTemplate.AddComponent<TrailRenderer>();
            Shader sprite = Shader.Find("Sprites/Default");
            trailMat = sprite != null ? new Material(sprite) : Mat(Color.white);
            tr.sharedMaterial = trailMat;
            tr.time = 0.22f;
            tr.minVertexDistance = 0.05f;
            tr.widthMultiplier = ballSize * 0.8f;
            tr.widthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
            Gradient g = new Gradient();
            g.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.6f, 1f, 1f), 0f), new GradientColorKey(new Color(0.5f, 0.2f, 1f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = g;
            tr.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    // ネオン風の円形アリーナにする
    void SetupLook()
    {
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.005f, 0.03f);
            cam.transform.SetPositionAndRotation(Arena.CameraPos, Arena.CameraRot);
            UniversalAdditionalCameraData data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data != null) data.renderPostProcessing = true;
        }

        // 四角い部屋の壁と床は使わない
        foreach (string n in new string[] { "Wall1", "Wall2", "Wall3", "Wall4", "NeonGrid", "ArenaDeco" })
        {
            GameObject go = GameObject.Find(n);
            if (go != null) go.SetActive(false);
        }
        GameObject floor = GameObject.Find("Floor");
        if (floor != null)
        {
            Renderer fr = floor.GetComponent<Renderer>();
            if (fr != null) fr.enabled = false;
            Collider fc = floor.GetComponent<Collider>();
            if (fc != null) fc.enabled = false;
        }

        // パドルは細長く
        if (Paddle != null)
        {
            Paddle.transform.localScale = new Vector3(2.2f, 0.6f, 0.5f);
            paddleBaseWidth = 2.2f;
            Paint(Paddle.gameObject, ColPaddle);
        }

        bombMat = new Material(Mat(ColBomb));

        // テーマで色が変わる部分は専用のマテリアル
        floorMat = NewMat(ColFloor);
        gridMat = NewMat(ColGrid);
        rimMat = NewMat(ColWall);
        GameObject arena = new GameObject("ArenaDecoRuntime");
        BuildArenaDecor(arena.transform, floorMat, gridMat, rimMat, Mat(ColDanger));

        // Bloomなどのポストエフェクト
        Volume vol = FindFirstObjectByType<Volume>();
        if (vol != null)
        {
            VolumeProfile prof = vol.profile;
            Bloom bloom;
            if (!prof.TryGet(out bloom)) bloom = prof.Add<Bloom>(true);
            bloom.active = true;
            bloom.intensity.Override(1.6f);
            bloom.threshold.Override(0.9f);
            bloom.scatter.Override(0.7f);
            Vignette vig;
            if (prof.TryGet(out vig)) vig.intensity.Override(0.38f);
            if (!prof.TryGet(out chroma)) chroma = prof.Add<ChromaticAberration>(true);
            chroma.active = true;
            chroma.intensity.Override(0f);
        }
    }

    // ---- BGM(オリジナル曲。Resources/BGM/*.ogg)----
    [Header("BGM")]
    [Range(0f, 1f)] public float bgmVolume = 0.45f;
    AudioSource bgm;
    string bgmName;
    float bgmTarget = 1f; // 音量の倍率(ポーズ中などは下げる)

    void PlayBgm(string name)
    {
        if (bgm == null || name == bgmName) return;
        AudioClip clip = Resources.Load<AudioClip>("BGM/" + name);
        if (clip == null) return;
        bgmName = name;
        bgm.clip = clip;
        bgm.volume = 0f; // フェードインさせる
        bgm.Play();
    }

    void TickBgm(float udt)
    {
        if (bgm == null) return;
        float target = bgmVolume * bgmTarget;
        bgm.volume = Mathf.MoveTowards(bgm.volume, target, udt * 0.6f);
    }

    void SetupAudio()
    {
        bgm = gameObject.AddComponent<AudioSource>();
        bgm.playOnAwake = false;
        bgm.loop = true;
        bgm.spatialBlend = 0f;
        bgm.priority = 0;
        sfx = new AudioSource[8];
        for (int i = 0; i < sfx.Length; i++)
        {
            sfx[i] = gameObject.AddComponent<AudioSource>();
            sfx[i].playOnAwake = false;
            sfx[i].spatialBlend = 0f;
        }
        sPaddle = Tone("paddle", 440f, 660f, 0.08f, 0.30f, 1);
        sHit = Tone("hit", 880f, 880f, 0.05f, 0.22f, 1);
        sBreak = Tone("break", 660f, 1320f, 0.09f, 0.25f, 1);
        sMetal = Tone("metal", 1800f, 1650f, 0.07f, 0.20f, 0);
        sWall = Tone("wall", 220f, 200f, 0.04f, 0.15f, 1);
        sPower = Tone("power", 523f, 1568f, 0.30f, 0.25f, 1);
        sMiss = Tone("miss", 420f, 70f, 0.55f, 0.35f, 1);
        sClear = Tone("clear", 523f, 2093f, 0.70f, 0.25f, 1);
        sExplode = Tone("explode", 0f, 0f, 0.40f, 0.45f, 2);
        sLaunch = Tone("launch", 300f, 900f, 0.12f, 0.25f, 1);
    }

    void SetupUI()
    {
        Canvas canvas = scoreText != null ? scoreText.canvas : FindFirstObjectByType<Canvas>();
        if (canvas == null) return;

        // 画面サイズが変わってもUIの大きさが揃うようにする
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
        }

        if (scoreText == null) scoreText = MakeText(canvas, "ScoreText", new Vector2(0, 1), new Vector2(36, -22), 52, TextAlignmentOptions.TopLeft);
        else
        {
            RectTransform rt = scoreText.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(36, -22);
            rt.sizeDelta = new Vector2(600, 90);
            scoreText.alignment = TextAlignmentOptions.TopLeft;
            scoreText.textWrappingMode = TextWrappingModes.NoWrap;
            scoreText.fontSize = 52;
        }
        livesText = MakeText(canvas, "LivesText", new Vector2(1, 1), new Vector2(-36, -22), 52, TextAlignmentOptions.TopRight);
        stageText = MakeText(canvas, "StageText", new Vector2(0.5f, 1), new Vector2(0, -22), 44, TextAlignmentOptions.Top);
        centerText = MakeText(canvas, "CenterText", new Vector2(0.5f, 0.5f), new Vector2(0, 110), 150, TextAlignmentOptions.Center);
        subText = MakeText(canvas, "SubText", new Vector2(0.5f, 0.5f), new Vector2(0, -10), 44, TextAlignmentOptions.Top);
        comboText = MakeText(canvas, "ComboText", new Vector2(1, 1), new Vector2(-36, -90), 46, TextAlignmentOptions.TopRight);
        powerText = MakeText(canvas, "PowerText", new Vector2(0.5f, 0), new Vector2(0, 24), 38, TextAlignmentOptions.Bottom);

        // ボスのHPバー
        bossBarRoot = new GameObject("BossBar", typeof(RectTransform));
        bossBarRoot.transform.SetParent(canvas.transform, false);
        RectTransform root = (RectTransform)bossBarRoot.transform;
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 1f);
        root.anchoredPosition = new Vector2(0, -140);
        root.sizeDelta = new Vector2(720, 20);
        Image bg = bossBarRoot.AddComponent<Image>();
        bg.color = new Color(0.15f, 0.05f, 0.2f, 0.85f);
        bg.raycastTarget = false;
        GameObject fill = new GameObject("Fill", typeof(RectTransform));
        fill.transform.SetParent(bossBarRoot.transform, false);
        bossBarFill = (RectTransform)fill.transform;
        bossBarFill.anchorMin = new Vector2(0f, 0f);
        bossBarFill.anchorMax = new Vector2(1f, 1f);
        bossBarFill.pivot = new Vector2(0f, 0.5f);
        bossBarFill.offsetMin = new Vector2(3, 3);
        bossBarFill.offsetMax = new Vector2(-3, -3);
        Image fi = fill.AddComponent<Image>();
        fi.color = new Color(1f, 0.25f, 0.5f);
        fi.raycastTarget = false;
        bossNameText = MakeText(canvas, "BossName", new Vector2(0.5f, 1f), new Vector2(0, -84), 34, TextAlignmentOptions.Top);
        bossBarRoot.SetActive(false);

        // 必殺技ゲージ(画面下)
        gaugeRoot = new GameObject("BlastGauge", typeof(RectTransform));
        gaugeRoot.transform.SetParent(canvas.transform, false);
        RectTransform gr = (RectTransform)gaugeRoot.transform;
        gr.anchorMin = gr.anchorMax = gr.pivot = new Vector2(0.5f, 0f);
        gr.anchoredPosition = new Vector2(0, 80);
        gr.sizeDelta = new Vector2(620, 22);
        Image gbg = gaugeRoot.AddComponent<Image>();
        gbg.color = new Color(0.12f, 0.05f, 0.2f, 0.85f);
        gbg.raycastTarget = false;
        GameObject gf = new GameObject("Fill", typeof(RectTransform));
        gf.transform.SetParent(gaugeRoot.transform, false);
        gaugeFill = (RectTransform)gf.transform;
        gaugeFill.anchorMin = Vector2.zero;
        gaugeFill.anchorMax = Vector2.one;
        gaugeFill.pivot = new Vector2(0f, 0.5f);
        gaugeFill.offsetMin = new Vector2(3, 3);
        gaugeFill.offsetMax = new Vector2(-3, -3);
        gaugeFillImage = gf.AddComponent<Image>();
        gaugeFillImage.raycastTarget = false;
        gaugeText = MakeText(canvas, "GaugeText", new Vector2(0.5f, 0f), new Vector2(0, 108), 30, TextAlignmentOptions.Bottom);
        gaugeRoot.SetActive(false);
        gaugeText.gameObject.SetActive(false);

        // ランキングの表(暗い板の上に文字)
        rankPanel = new GameObject("RankingPanel", typeof(RectTransform));
        rankPanel.transform.SetParent(canvas.transform, false);
        RectTransform rp = (RectTransform)rankPanel.transform;
        rp.anchorMin = rp.anchorMax = rp.pivot = new Vector2(0.5f, 0.5f);
        rp.anchoredPosition = new Vector2(0, -100);
        rp.sizeDelta = new Vector2(1000, 800);
        Image rbg = rankPanel.AddComponent<Image>();
        rbg.color = new Color(0.04f, 0.0f, 0.10f, 0.82f);
        rbg.raycastTarget = false;
        rankText = MakeText(canvas, "RankText", new Vector2(0.5f, 0.5f), Vector2.zero, 32, TextAlignmentOptions.Center);
        rankText.transform.SetParent(rankPanel.transform, false);
        RectTransform rtr = rankText.rectTransform;
        rtr.anchorMin = Vector2.zero;
        rtr.anchorMax = Vector2.one;
        rtr.offsetMin = new Vector2(20, 20);
        rtr.offsetMax = new Vector2(-20, -20);
        rankText.lineSpacing = 6f;
        rankPanel.SetActive(false);

        centerText.outlineWidth = 0.12f;
        centerText.outlineColor = new Color32(40, 0, 80, 255);
        centerText.enableVertexGradient = true;
        centerText.colorGradient = new VertexGradient(new Color(0.4f, 1f, 1f), new Color(0.4f, 1f, 1f), new Color(1f, 0.3f, 0.9f), new Color(1f, 0.3f, 0.9f));
    }

    // =========================================================
    void Update()
    {
        float udt = Demo ? 1f / DemoDirector.Fps : Time.unscaledDeltaTime;
        TickBgm(udt);
        stateTimer += udt;

        bool action = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0);

        switch (State)
        {
            case GameState.Title:
                if (!showingRanking && (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow)))
                {
                    Difficulty.Level = (Difficulty.Level + (Input.GetKeyDown(KeyCode.RightArrow) ? 1 : 2)) % 3;
                    lives = Difficulty.Lives;
                    Play(sHit, 1.2f + Difficulty.Level * 0.2f);
                    EnterTitle();
                    UpdateHud();
                }
                else if (Input.GetKeyDown(KeyCode.Tab))
                {
                    showingRanking = !showingRanking;
                    if (showingRanking) ShowRanking("RANKING", -1, "TAB : BACK     CLICK / SPACE : START");
                    else EnterTitle();
                }
                else if (action) EnterReady(null);
                break;
            case GameState.Ready:
                if (action && stateTimer > 0.2f) Launch();
                break;
            case GameState.Playing:
                TickPowers(Time.deltaTime);
                TickShooting(Time.deltaTime);
                stageTime += Time.deltaTime;
                if (blastGauge >= 1f && (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.LeftShift)))
                    FireComboBlast();
                if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape)) SetPaused(true);
                break;
            case GameState.Paused:
                if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape) || action) SetPaused(false);
                break;
            case GameState.GameOver:
                if (enteringName)
                {
                    TickNameEntry();
                    break;
                }
                if ((action || Input.GetKeyDown(KeyCode.R)) && stateTimer > 1.0f)
                {
                    skipTitle = !gameCleared; // クリア後はタイトルへ戻る
                    Time.timeScale = 1f;
                    SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                }
                break;
        }

        // 視点の切り替え(V)とマウスカーソル
        if (Input.GetKeyDown(KeyCode.V)) followCamera = !followCamera;
        if (Paddle != null) Paddle.followCameraMode = followCamera;
        bool lockCursor = followCamera && (State == GameState.Ready || State == GameState.Playing) && Application.isFocused;
        Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !lockCursor;
        if (followCamera && (State == GameState.Ready || State == GameState.Playing))
            camHeight = Mathf.Clamp(camHeight - Input.GetAxis("Mouse Y") * 0.15f, 1.6f, 9f);

        if (State != GameState.Playing && Paddle != null)
        {
            Renderer pr = Paddle.GetComponent<Renderer>();
            if (pr != null && !pr.enabled) pr.enabled = true;
        }

        // 点滅する案内文
        if (subText != null && (State == GameState.Title || State == GameState.Ready || (State == GameState.GameOver && !enteringName)))
            subText.alpha = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
        else if (subText != null) subText.alpha = 1f;

        // 必殺技ゲージの表示
        bool showGauge = State == GameState.Playing || State == GameState.Ready || State == GameState.Paused;
        if (gaugeRoot != null)
        {
            gaugeRoot.SetActive(showGauge);
            gaugeText.gameObject.SetActive(showGauge);
            if (showGauge)
            {
                gaugeFill.localScale = new Vector3(Mathf.Max(0.0001f, blastGauge), 1f, 1f);
                if (blastGauge >= 1f)
                {
                    float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f);
                    gaugeFillImage.color = Color.Lerp(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.4f, 0.9f), k);
                    gaugeText.text = "<color=#FFE066>COMBO BLAST READY!</color>  <size=24>RIGHT CLICK / E</size>";
                    gaugeText.alpha = 0.6f + 0.4f * k;
                }
                else
                {
                    gaugeFillImage.color = new Color(0.4f, 0.9f, 1f);
                    gaugeText.text = "<size=24><color=#9F8CFF>COMBO BLAST " + Mathf.FloorToInt(blastGauge * 100f) + "%</color></size>";
                    gaugeText.alpha = 1f;
                }
            }
        }

        // コンボ表示のフェード
        if (comboText != null)
        {
            comboTextTimer -= udt;
            comboText.alpha = Mathf.Clamp01(comboTextTimer / 0.4f);
        }

        // パドルの幅(ワイド中は広がる)と当たった時の潰れ
        if (Paddle != null)
        {
            float target = wideTimer > 0f ? paddleBaseWidth * 1.7f : paddleBaseWidth;
            Vector3 s = Paddle.transform.localScale;
            s.x = Mathf.MoveTowards(s.x, target, 6f * Time.deltaTime);
            paddleSquash = Mathf.MoveTowards(paddleSquash, 0f, 4f * Time.deltaTime);
            s.y = 0.6f * (1f - paddleSquash * 0.35f);
            Paddle.transform.localScale = s;
            Paddle.canMove = State == GameState.Ready || State == GameState.Playing;
        }

        // 爆弾ブロックの脈打つ光
        if (bombMat != null)
        {
            float k = 0.7f + 0.5f * Mathf.Sin(Time.time * 8f);
            SetMatColor(bombMat, ColBomb * k);
        }

        // ボールの色(貫通中はピンク)
        Material ballMat = Mat(PierceActive ? ColBallPierce : ColBall);
        for (int i = 0; i < balls.Count; i++)
        {
            if (balls[i] == null) continue;
            Renderer r = balls[i].GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != ballMat) r.sharedMaterial = ballMat;
        }

        // ボスのHPバー(なめらかに減る)
        if (bossBarRoot != null)
        {
            bool show = boss != null && State != GameState.Title;
            if (bossBarRoot.activeSelf != show) bossBarRoot.SetActive(show);
            if (bossNameText != null) bossNameText.gameObject.SetActive(show);
            if (show)
            {
                float target = (float)boss.Hp / Mathf.Max(1, boss.MaxHp);
                bossBarShown = Mathf.MoveTowards(bossBarShown, target, udt * 1.5f);
                bossBarFill.localScale = new Vector3(Mathf.Max(0.0001f, bossBarShown), 1f, 1f);
                bossNameText.text = (boss.Raging ? "<color=#FF3344>RAGE! </color>" : "") + "BOSS  " + boss.BossName;
            }
        }

        // 弾に当たったパドルは赤く点滅
        if (Paddle != null)
        {
            Renderer pr = Paddle.GetComponent<Renderer>();
            Color pc = Paddle.Stunned && Mathf.Repeat(Time.time * 12f, 1f) < 0.5f ? new Color(3f, 0.3f, 0.2f) : ColPaddle;
            if (pr != null) pr.sharedMaterial = Mat(pc);
        }

        if (chroma != null)
        {
            chromaPulse = Mathf.MoveTowards(chromaPulse, 0f, udt * 2.5f);
            chroma.intensity.value = chromaPulse;
        }
    }

    void LateUpdate()
    {
        if (cam == null) return;

        // 視点: パドルの後ろから中央を見る / 上から全体を見下ろす
        Vector3 targetPos;
        Quaternion targetRot;
        if (followCamera && Paddle != null)
        {
            Vector3 outward = Arena.Outward(Paddle.transform.position);
            targetPos = Arena.Center + outward * (Arena.PaddleRadius + 4.2f) + Vector3.up * camHeight;
            Vector3 look = Arena.Center - outward * 1.5f;
            look.y = 0.5f;
            targetRot = Quaternion.LookRotation(look - targetPos, Vector3.up);
        }
        else
        {
            targetPos = Arena.CameraPos;
            targetRot = Arena.CameraRot;
        }
        if (!camInit) { camPos = targetPos; camRot = targetRot; camInit = true; }
        float k = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
        camPos = Vector3.Lerp(camPos, targetPos, k);
        camRot = Quaternion.Slerp(camRot, targetRot, k);

        Vector3 shake = Vector3.zero;
        if (shakeTime > 0f)
        {
            shakeTime -= Time.unscaledDeltaTime;
            float s = Mathf.Clamp01(shakeTime / Mathf.Max(0.0001f, shakeDuration));
            shake = Random.insideUnitSphere * shakePower * s;
        }
        cam.transform.SetPositionAndRotation(camPos + shake, camRot);
    }

    // ---- 連射 ----
    void TickShooting(float dt)
    {
        fireCooldown -= dt;
        tripleTimer = Mathf.Max(0f, tripleTimer - dt);
        bool trigger = Input.GetKey(KeyCode.Space) || Input.GetMouseButton(0) || demoFire;
        if (trigger && fireCooldown <= 0f && Paddle != null)
        {
            fireCooldown = fireInterval;
            Transform pt = Paddle.transform;
            Vector3 origin = pt.position + pt.forward * 0.7f;
            FireShot(origin, pt.forward, Random.Range(-3f, 3f));
            if (tripleTimer > 0f)
            {
                FireShot(origin, pt.forward, -14f);
                FireShot(origin, pt.forward, 14f);
            }
            Play(sLaunch, Random.Range(1.6f, 1.9f));
        }

        // しばらく何も壊さないとコンボが切れる
        if (combo > 0)
        {
            comboTimer -= dt;
            if (comboTimer <= 0f) combo = 0;
        }

        // 被弾後の無敵時間はパドルが点滅
        invulnTimer = Mathf.Max(0f, invulnTimer - dt);
        if (Paddle != null)
        {
            Renderer pr = Paddle.GetComponent<Renderer>();
            if (pr != null) pr.enabled = invulnTimer <= 0f || Mathf.Repeat(Time.time * 14f, 1f) < 0.5f;
        }
    }

    void FireShot(Vector3 origin, Vector3 forward, float angle)
    {
        // 上限を超えたら古いボールから消す
        while (balls.Count >= maxShots)
        {
            BallLauncher old = balls[0];
            balls.RemoveAt(0);
            if (old != null) Destroy(old.gameObject);
        }
        BallLauncher b = SpawnBall(origin);
        if (b != null) b.Launch(Quaternion.AngleAxis(angle, Vector3.up) * forward);
    }

    // ボスの弾やビームに当たったとき(残機が減る)
    public void TakeHit(string label)
    {
        if (invulnTimer > 0f || State != GameState.Playing || Demo) return;
        invulnTimer = Difficulty.Invuln;
        lives--;
        combo = 0;
        stageDamage++;
        Play(sMiss, 1f);
        Shake(0.45f, 0.35f);
        chromaPulse = 1.2f;
        if (Paddle != null)
        {
            Paddle.Stun(0.4f);
            FloatingText.Spawn(label, Paddle.transform.position + Vector3.up, new Color(1f, 0.35f, 0.3f), 6f, cam);
        }
        UpdateHud();
        if (lives <= 0) GameOver();
    }

    void TickPowers(float dt)
    {
        wideTimer = Mathf.Max(0f, wideTimer - dt);
        pierceTimer = Mathf.Max(0f, pierceTimer - dt);
        slowTimer = Mathf.Max(0f, slowTimer - dt);

        if (powerText == null) return;
        string s = "";
        if (wideTimer > 0f) s += "<color=#55FF99>WIDE " + Mathf.CeilToInt(wideTimer) + "</color>   ";
        if (pierceTimer > 0f) s += "<color=#FF66DD>PIERCE " + Mathf.CeilToInt(pierceTimer) + "</color>   ";
        if (slowTimer > 0f) s += "<color=#FFE066>SLOW " + Mathf.CeilToInt(slowTimer) + "</color>   ";
        if (tripleTimer > 0f) s += "<color=#66E5FF>TRIPLE " + Mathf.CeilToInt(tripleTimer) + "</color>";
        powerText.text = s;
    }

    // =========================================================
    // 状態の切り替え
    void EnterTitle()
    {
        PlayBgm("title");
        bgmTarget = 1f;
        showingRanking = false;
        State = GameState.Title;
        stateTimer = 0f;
        ShowCenter("COMBO BLAST",
            "CLICK OR PRESS SPACE TO START\n\n<size=48>DIFFICULTY  «  " + Difficulty.Label + "  »  <size=28><color=#C8B8FF>LEFT / RIGHT</color></size></size>\n\n<size=32><color=#C8B8FF>MOUSE / A D : MOVE      HOLD CLICK / SPACE : RAPID FIRE\nV : CAMERA      RIGHT CLICK / E : COMBO BLAST      ESC : PAUSE</color>\n\n<size=38>BEST " + highScore.ToString("D5") + "      <color=#FFE066>TAB : RANKING</color></size></size>");
    }

    void EnterReady(string title)
    {
        PlayBgm("stage" + (stageIndex % 5 + 1));
        bgmTarget = 1f;
        State = GameState.Ready;
        stateTimer = 0f;
        fireCooldown = 0.3f;
        int n = stageIndex + 1;
        ShowCenter(title != null ? title : "STAGE " + n,
            "<size=56>" + StageNames[stageIndex % StageNames.Length] + "</size>" +
            (boss != null ? "\n<color=#FF5577>BOSS : " + boss.BossName + "</color>" : "") +
            (StageRank.Best(stageIndex) != "" ? "\n<size=32>BEST RANK <color=" + StageRank.ColorOf(StageRank.Best(stageIndex)) + ">" + StageRank.Best(stageIndex) + "</color>   TARGET TIME " + StageRank.FormatTime(StageRank.ParTime(stageIndex)) + "</size>" : "\n<size=32>TARGET TIME " + StageRank.FormatTime(StageRank.ParTime(stageIndex)) + "</size>") +
            "\n\nCLICK OR PRESS SPACE TO GO");
        UpdateHud();
    }

    void Launch()
    {
        State = GameState.Playing;
        HideCenter();
        fireCooldown = 0.25f; // 開始のクリックでいきなり撃たない
        Play(sLaunch, 1f);
    }

    void SetPaused(bool p)
    {
        bgmTarget = p ? 0.35f : 1f;
        if (p)
        {
            State = GameState.Paused;
            Time.timeScale = 0f;
            ShowCenter("PAUSE", "PRESS P TO RESUME");
        }
        else
        {
            State = GameState.Playing;
            Time.timeScale = 1f;
            HideCenter();
        }
    }

    void LoseLife()
    {
        lives--;
        combo = 0;
        Play(sMiss, 1f);
        Shake(0.45f, 0.35f);
        chromaPulse = 1f;
        ClearPowers();
        ClearBullets();
        UpdateHud();
        if (lives <= 0) GameOver();
        else EnterReady("MISS!");
    }

    void GameOver()
    {
        if (!gameCleared) bgmTarget = 0.4f;
        State = GameState.GameOver;
        stateTimer = 0f;
        ClearBalls();
        ClearBullets();
        newRank = -1;
        int rank = Ranking.RankOf(score);
        if (rank >= 0)
        {
            // ランクイン: 名前を入力してもらう
            enteringName = true;
            entryName = PlayerPrefs.GetString("LastName", "");
            if (entryName.Length > Ranking.MaxNameLength) entryName = entryName.Substring(0, Ranking.MaxNameLength);
            Play(sClear, 1.2f);
            UpdateNameEntry(rank);
        }
        else
        {
            ShowGameOverRanking();
        }
    }

    // 名前入力(A-Z, 0-9, BackSpaceで消す, Enterで決定)
    void TickNameEntry()
    {
        if (stateTimer < 0.5f) return; // ゲームオーバー直前の入力を拾わない
        bool done = false;
        if (Demo)
        {
            // 自動プレイでは名前を1文字ずつ打ち込んで決定する
            string demoName = "COMBO";
            if (entryName.Length > demoName.Length || !demoName.StartsWith(entryName, System.StringComparison.Ordinal)) entryName = "";
            if (stateTimer > 1f + entryName.Length * 0.25f && entryName.Length < demoName.Length) { entryName += demoName[entryName.Length]; Play(sHit, 1.4f); }
            if (entryName == demoName && stateTimer > 3.2f) done = true;
        }
        foreach (char ch in Input.inputString)
        {
            if (ch == '\b')
            {
                if (entryName.Length > 0) entryName = entryName.Substring(0, entryName.Length - 1);
            }
            else if (ch == '\n' || ch == '\r')
            {
                done = true;
            }
            else if (entryName.Length < Ranking.MaxNameLength && (char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' || ch == '.') && ch < 128)
            {
                entryName += char.ToUpperInvariant(ch);
                Play(sHit, 1.4f);
            }
        }
        if (Input.GetKeyDown(KeyCode.KeypadEnter)) done = true;

        if (done)
        {
            if (entryName.Length == 0) entryName = "PLAYER";
            if (!Demo) PlayerPrefs.SetString("LastName", entryName);
            newRank = Ranking.Add(entryName, score, gameCleared ? Stages.Length + 1 : stageIndex + 1, maxCombo, Difficulty.Level);
            highScore = Ranking.Best();
            enteringName = false;
            stateTimer = 0f;
            Play(sPower, 1f);
            ShowGameOverRanking();
        }
        else
        {
            UpdateNameEntry(Ranking.RankOf(score));
        }
    }

    void UpdateNameEntry(int rank)
    {
        string cursor = Mathf.Repeat(Time.unscaledTime * 2f, 1f) < 0.5f ? "_" : " ";
        string head = rank == 0 ? "NEW RECORD!" : "RANK IN!  No." + (rank + 1);
        ShowCenter(gameCleared ? "CONGRATULATIONS!" : head,
            (gameCleared ? "<color=#FF99DD>" + head + "</color>\n" : "") +
            "SCORE " + score.ToString("D6") + "    " + StageLabel() + "    MAX COMBO " + maxCombo +
            "\n\n<color=#FFE066>ENTER YOUR NAME</color>\n<size=80><mspace=0.7em>" + entryName + cursor + "</mspace></size>" +
            "\n<size=30>A-Z / 0-9 : TYPE     BACKSPACE : DELETE     ENTER : OK</size>");
        if (subText != null) subText.alpha = 1f;
    }

    void ShowGameOverRanking()
    {
        ShowRanking(gameCleared ? "ALL CLEAR!" : "GAME OVER", newRank,
            "<size=30>SCORE " + score.ToString("D6") + "    " + StageLabel() + "    MAX COMBO " + maxCombo +
            "\n<color=#66E5FF>" + (gameCleared ? "PRESS SPACE TO TITLE" : "PRESS SPACE TO RETRY") + "</color></size>");
    }

    // ランキングの表を出す。title は上に大きく、footer は表の下に
    void ShowRanking(string title, int highlight, string footer)
    {
        ShowCenter(title, "");
        if (subText != null) subText.gameObject.SetActive(false);
        if (centerText != null) centerText.rectTransform.anchoredPosition = new Vector2(0, 395);
        if (rankPanel != null)
        {
            rankPanel.SetActive(true);
            rankText.text = Ranking.Format(highlight) + "\n" + footer;
        }
    }

    IEnumerator StageClearRoutine(int bossBonus = 0)
    {
        State = GameState.StageClear;
        stateTimer = 0f;
        ClearBalls();
        ClearPowers();
        ClearBullets();
        if (bossBonus > 0) yield return StartCoroutine(WaitReal(1.0f)); // ボスの爆発を見せる
        StageRank.Result rank = StageRank.Evaluate(stageIndex, stageTime, stageDamage, stageMaxCombo);
        bool newBest = StageRank.Record(stageIndex, rank.rank);
        stageRanks.Add(rank.rank);
        int bonus = 1000 + lives * 200 + bossBonus + rank.bonus;
        score += bonus;
        UpdateHud();
        Play(sClear, 1f);
        Shake(0.3f, 0.25f);
        chromaPulse = 0.8f;
        string rc = StageRank.ColorOf(rank.rank);
        ShowCenter(bossBonus > 0 ? "BOSS DEFEATED!" : "STAGE CLEAR!",
            "<size=40>RANK</size>  <size=110><color=" + rc + ">" + rank.rank + "</color></size>" +
            (newBest ? "  <color=#FFE066>NEW BEST!</color>" : "") +
            "\n<size=32>TIME " + StageRank.FormatTime(rank.time) + " / " + StageRank.FormatTime(StageRank.ParTime(stageIndex)) +
            "     DAMAGE " + rank.damage + "     MAX COMBO " + rank.combo + "</size>" +
            "\n\nBONUS +" + bonus);
        if (subText != null) subText.alpha = 1f;
        if (rank.rank == "S") Play(sPower, 1.2f);
        yield return StartCoroutine(WaitReal(3.2f));
        if (stageIndex >= Stages.Length - 1)
        {
            yield return StartCoroutine(GameClearRoutine());
            yield break;
        }
        stageIndex++;
        BuildStage(stageIndex);
        EnterReady(null);
    }

    // 5面のボスを倒したらゲームクリア。花火を上げて称える
    IEnumerator GameClearRoutine()
    {
        PlayBgm("ending");
        bgmTarget = 1f;
        gameCleared = true;
        int bonus = 10000 + lives * 3000;
        score += bonus;
        UpdateHud();
        if (bossBarRoot != null) bossBarRoot.SetActive(false);
        Play(sClear, 0.8f);
        chromaPulse = 1f;
        if (centerText != null)
            centerText.colorGradient = new VertexGradient(new Color(1f, 0.95f, 0.5f), new Color(1f, 0.95f, 0.5f), new Color(1f, 0.45f, 0.85f), new Color(1f, 0.45f, 0.85f));
        ShowCenter("CONGRATULATIONS!",
            "<color=#FFE066>ALL 5 STAGES CLEARED!</color>  " + Difficulty.Label + "\nYOU ARE THE COMBO MASTER\n<size=40>" + RankSummary() + "</size>\n<size=38>ALL CLEAR BONUS +" + bonus + "</size>");
        if (subText != null) subText.alpha = 1f;

        Color[] fireColors = {
            new Color(3f, 1f, 2.5f), new Color(1f, 2.6f, 3f), new Color(3f, 2.6f, 0.6f),
            new Color(1f, 3f, 1.2f), new Color(3f, 0.8f, 0.6f), new Color(2.4f, 1.4f, 3f) };
        float t = 0f;
        int n = 0;
        while (t < 5f)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            float r = Random.Range(0f, Arena.PaddleRadius);
            Vector3 p = Arena.Center + new Vector3(Mathf.Cos(a) * r, Random.Range(2f, 6f), Mathf.Sin(a) * r);
            SpawnShards(p, fireColors[n % fireColors.Length], 28);
            Play(sExplode, Random.Range(1.2f, 1.9f));
            if (n % 4 == 0) Play(sPower, Random.Range(0.9f, 1.3f));
            Shake(0.12f, 0.12f);
            n++;
            float wait = Random.Range(0.18f, 0.35f);
            t += wait;
            yield return StartCoroutine(WaitReal(wait));
        }
        yield return StartCoroutine(WaitReal(0.8f));
        GameOver();
    }

    string RankSummary()
    {
        string s = "RANKS ";
        foreach (string r in stageRanks) s += " <color=" + StageRank.ColorOf(r) + ">" + r + "</color>";
        return s;
    }

    // 必殺技 COMBO BLAST: 敵の弾・雷・竜巻を全部消し、扇状に貫通弾を撃ち、ボスに大ダメージ
    void FireComboBlast()
    {
        blastGauge = 0f;
        invulnTimer = Mathf.Max(invulnTimer, 1.5f);
        Play(sExplode, 0.7f);
        Play(sPower, 0.8f);
        Shake(0.5f, 0.45f);
        chromaPulse = 1.6f;
        HitStop(0.1f);

        // 敵の攻撃を全部消す(消した弾はスコアになる)
        for (int i = bullets.Count - 1; i >= 0; i--)
        {
            Bullet b = bullets[i];
            if (b == null) continue;
            score += 20;
            SpawnShards(b.transform.position, new Color(3f, 2.6f, 0.6f), 3);
            Destroy(b.gameObject);
        }
        bullets.Clear();
        foreach (Tornado t in FindObjectsByType<Tornado>(FindObjectsSortMode.None)) Destroy(t.gameObject);
        foreach (LightningStrike l in FindObjectsByType<LightningStrike>(FindObjectsSortMode.None)) Destroy(l.gameObject);

        if (Paddle != null)
        {
            Transform pt = Paddle.transform;
            Vector3 origin = pt.position + pt.forward * 0.7f;
            for (int i = 0; i < 21; i++) FireShot(origin, pt.forward, -60f + i * 6f);
            FloatingText.Spawn("COMBO BLAST!!", pt.position + Vector3.up * 2f, new Color(1f, 0.85f, 0.3f), 12f, cam);
            ComboBlastWave.Spawn(this, pt.position);
        }
        pierceTimer = Mathf.Max(pierceTimer, 3f); // 少しの間ボールが貫通する

        if (boss != null) boss.TakeDamage(Mathf.CeilToInt(boss.MaxHp * 0.15f), boss.transform.position + Vector3.up);
        UpdateHud();
    }

    string StageLabel()
    {
        return gameCleared ? "<color=#FFE066>ALL CLEAR</color>" : "STAGE " + (stageIndex + 1);
    }

    // =========================================================
    // ステージ
    void BuildStage(int index)
    {
        ClearBullets();
        stageGeneration++;
        stageTime = 0f;
        stageDamage = 0;
        stageMaxCombo = 0;
        ApplyTheme(index);
        BuildBlocks(index);
        SpawnBoss(index);
        UpdateHud();
    }

    void BuildBlocks(int index)
    {
        foreach (Block b in blocks) if (b != null) Destroy(b.gameObject);
        blocks.Clear();
        breakableLeft = 0;
        brokenThisStage = 0;
        if (blockTemplate == null) return;

        int lap = index / Stages.Length; // 一周したら硬くなる
        int order = 0;

        // エディタで置いたステージならその配置を使う
        if (sceneLayout != null && index % Stages.Length == sceneLayoutStage)
        {
            foreach (PlacedBlock pb in sceneLayout)
            {
                int hp = pb.hp;
                if (pb.type == BlockType.Normal && !pb.item) hp = Mathf.Min(3, hp + lap);
                Block block = SpawnBlock(pb.position, pb.rotation, pb.scale, "Block_" + order);
                block.Setup(this, pb.type, hp, pb.item, 0.15f + order * 0.025f);
                blocks.Add(block);
                if (block.Breakable) breakableLeft++;
                order++;
            }
            UpdateHud();
            return;
        }

        string[] rings = Stages[index % Stages.Length];
        for (int ring = 0; ring < rings.Length; ring++)
        {
            string line = rings[ring];
            for (int i = 0; i < line.Length; i++)
            {
                BlockType type;
                int hp;
                bool item;
                if (!ParseCell(line[i], out type, out hp, out item)) continue;
                if (type == BlockType.Normal && !item) hp = Mathf.Min(3, hp + lap);

                Vector3 pos, scale;
                Quaternion rot;
                Arena.BlockPose(ring, i, line.Length, out pos, out rot, out scale);
                Block block = SpawnBlock(pos, rot, scale, "Block_" + ring + "_" + i);
                block.Setup(this, type, hp, item, 0.15f + order * 0.02f);
                blocks.Add(block);
                if (block.Breakable) breakableLeft++;
                order++;
            }
        }
    }

    Block SpawnBlock(Vector3 pos, Quaternion rot, Vector3 scale, string objName)
    {
        GameObject go = Instantiate(blockTemplate, pos, rot);
        go.name = objName;
        go.transform.localScale = scale;
        go.SetActive(true);
        return go.GetComponent<Block>();
    }

    // =========================================================
    // ボール
    void EnsureHeldBall()
    {
        balls.RemoveAll(b => b == null);
        if (balls.Count == 0 && Paddle != null)
        {
            BallLauncher b = SpawnBall(Paddle.transform.position + Paddle.transform.forward * 0.85f);
            if (b != null) b.Hold(Paddle.transform);
        }
    }

    BallLauncher SpawnBall(Vector3 pos)
    {
        if (ballTemplate == null) return null;
        GameObject go = Instantiate(ballTemplate, new Vector3(pos.x, 1f, pos.z), Quaternion.identity);
        go.name = "Ball";
        go.SetActive(true);
        BallLauncher b = go.GetComponent<BallLauncher>();
        b.gameManager = this;
        balls.Add(b);
        return b;
    }

    void ClearBalls()
    {
        foreach (BallLauncher b in balls) if (b != null) Destroy(b.gameObject);
        balls.Clear();
    }

    public void OnBallLost(BallLauncher ball)
    {
        balls.Remove(ball);
        Destroy(ball.gameObject);
        // 連射なので、ボールが外に出てもミスにはならない
    }

    // =========================================================
    // 当たり判定から呼ばれる
    public void OnPaddleHit(BallLauncher ball)
    {
        paddleSquash = 1f;
        Play(sPaddle, 1f);
    }

    public void OnWallHit(BallLauncher ball)
    {
        Play(sWall, 1f);
    }

    public void OnMetalHit(Block block)
    {
        Play(sMetal, Random.Range(0.95f, 1.05f));
        SpawnShards(block.transform.position, ColMetal, 3);
    }

    public void OnBlockDamaged(Block block)
    {
        score += 5;
        UpdateHud();
        Play(sHit, 1f + block.hp * 0.1f);
        SpawnShards(block.transform.position, ColorFor(block), 4);
        Shake(0.06f, 0.06f);
    }

    public void OnBlockBroken(Block block)
    {
        if (!block.Breakable) return;
        Vector3 pos = block.transform.position;
        blocks.Remove(block);
        breakableLeft--;
        brokenThisStage++;

        AddScore(block.maxHp * 10 + (block.type == BlockType.Explosive ? 40 : 0), pos);

        Color c = block.type == BlockType.Explosive ? ColBomb : ColorFor(block);
        Play(sBreak, Mathf.Min(2.2f, 1f + combo * 0.06f));
        SpawnShards(pos, c, 10);
        Shake(0.06f, 0.06f);
        if (block.type == BlockType.Explosive) HitStop(0.06f);
        StartCoroutine(RespawnBlock(block.transform.position, block.transform.rotation, block.transform.localScale, block.type, block.maxHp, stageGeneration));

        if (block.dropsItem || Random.value < powerUpChance) SpawnPowerUp(pos, block.dropsItem);
        if (block.type == BlockType.Explosive) StartCoroutine(Explode(pos));

        // ボスがいる面はボスを倒すとクリア。いない場合はブロックを全部壊すとクリア
        if (boss == null && breakableLeft <= 0 && State == GameState.Playing) StartCoroutine(StageClearRoutine());
    }

    // 壊したブロックは、しばらくすると同じ場所に復活する
    IEnumerator RespawnBlock(Vector3 pos, Quaternion rot, Vector3 scale, BlockType type, int hp, int generation)
    {
        yield return new WaitForSeconds(blockRespawnSeconds);
        while (State == GameState.Paused) yield return null;
        if (generation != stageGeneration || State == GameState.StageClear || State == GameState.GameOver) yield break;
        Block block = SpawnBlock(pos, rot, scale, "Block_Respawn");
        block.Setup(this, type, hp, false, 0f);
        blocks.Add(block);
        breakableLeft++;
        Play(sHit, 0.7f);
    }

    IEnumerator Explode(Vector3 pos)
    {
        Play(sExplode, Random.Range(0.9f, 1.1f));
        Shake(0.3f, 0.35f);
        chromaPulse = 1f;
        SpawnShards(pos, ColHp3, 14);
        yield return new WaitForSeconds(0.08f);
        Collider[] hits = Physics.OverlapSphere(pos, 2.0f);
        foreach (Collider h in hits)
        {
            Block b = h.GetComponent<Block>();
            if (b != null && b.Breakable) b.Hit(99);
        }
    }

    // スコア加算(コンボで倍率アップ)
    public void AddScore()
    {
        AddScore(10, Vector3.zero);
    }

    void AddScore(int basePoints, Vector3 at)
    {
        combo++;
        comboTimer = 1.5f;
        maxCombo = Mathf.Max(maxCombo, combo);
        stageMaxCombo = Mathf.Max(stageMaxCombo, combo);
        // コンボが長いほど必殺技ゲージが速く溜まる(ブロックはボスより多く溜まる)
        if (State == GameState.Playing && blastGauge < 1f)
        {
            blastGauge += (basePoints >= 30 ? 0.006f : 0.03f) * (1f + Mathf.Min(combo, 30) * 0.05f);
            if (blastGauge >= 1f)
            {
                blastGauge = 1f;
                Play(sPower, 1.5f);
                if (Paddle != null) FloatingText.Spawn("BLAST READY!", Paddle.transform.position + Vector3.up * 1.2f, new Color(1f, 0.9f, 0.3f), 7f, cam);
            }
        }
        float mult = 1f + (combo - 1) * 0.2f;
        int pts = Mathf.RoundToInt(basePoints * mult);
        score += pts;
        UpdateHud();

        if (at != Vector3.zero)
        {
            Color c = Color.Lerp(new Color(0.6f, 1f, 1f), new Color(1f, 0.4f, 0.9f), Mathf.Clamp01(combo / 15f));
            FloatingText.Spawn("+" + pts, at + Vector3.up * 0.6f, c, combo >= 10 ? 7f : 5f, cam);
        }
        if (combo >= 3 && comboText != null)
        {
            comboText.text = combo + " COMBO!  <size=32>x" + mult.ToString("0.0") + "</size>";
            comboText.color = Color.Lerp(new Color(0.5f, 1f, 1f), new Color(1f, 0.4f, 0.9f), Mathf.Clamp01(combo / 15f));
            comboTextTimer = 1.4f;
        }
    }

    // コンボのリセット
    public void ResetCombo()
    {
        combo = 0;
    }

    // =========================================================
    // ボス
    MagicCircle bossCircle;

    void SpawnBoss(int index)
    {
        if (boss != null) Destroy(boss.gameObject);
        boss = null;
        // ボスの足元に魔法陣(色はステージごと)
        if (bossCircle != null) Destroy(bossCircle.gameObject);
        Color bc = Boss.Colors[index % Boss.Colors.Length];
        bossCircle = MagicCircle.Create(null, new Vector3(Arena.Center.x, 0.56f, Arena.Center.z), 2.5f,
            Mat(bc * 1.6f), Mat(new Color(2.6f, 2.2f, 2.8f)));
        GameObject go = new GameObject("Boss");
        go.transform.position = new Vector3(Arena.Center.x, 1.1f, Arena.Center.z);
        go.AddComponent<BoxCollider>();
        go.AddComponent<Rigidbody>();
        boss = go.AddComponent<Boss>();
        boss.Setup(this, index);
        bossBarShown = 1f;
    }

    public void SpawnBullet(Vector3 pos, Vector3 velocity)
    {
        Color c = new Color(3f, 0.35f, 0.25f);
        GameObject go = MakeDeco(null, new Vector3(pos.x, 1f, pos.z), Vector3.one * 0.45f, Mat(c), PrimitiveType.Sphere);
        go.name = "BossBullet";
        Bullet b = go.AddComponent<Bullet>();
        b.Setup(this, velocity);
        bullets.Add(b);
    }

    public void RemoveBullet(Bullet b)
    {
        bullets.Remove(b);
        if (b != null) Destroy(b.gameObject);
    }

    void ClearBullets()
    {
        foreach (Bullet b in bullets) if (b != null) Destroy(b.gameObject);
        bullets.Clear();
    }

    public bool BallTouches(Vector3 p, float radius)
    {
        foreach (BallLauncher b in balls)
        {
            if (b == null || !b.Launched) continue;
            Vector3 d = b.transform.position - p;
            d.y = 0f;
            if (d.sqrMagnitude < radius * radius) return true;
        }
        return false;
    }

    public void OnBossFire(Boss b)
    {
        Play(sWall, 2.2f);
    }

    // 大技の名前を大きく出す
    public void OnBigMove(Boss b, string label)
    {
        Play(sLaunch, 0.4f);
        chromaPulse = 0.6f;
        FloatingText.Spawn(label, b.transform.position + Vector3.up * 2f, new Color(1f, 0.85f, 0.3f), 11f, cam);
    }

    public void OnLightningStrike(Vector3 p)
    {
        Play(sExplode, Random.Range(1.3f, 1.6f));
        Shake(0.2f, 0.3f);
        chromaPulse = Mathf.Max(chromaPulse, 0.8f);
        SpawnShards(p, new Color(3f, 3f, 4f), 8);
    }

    // 竜巻に近づいたボールを吸い込んで消す
    public void EatBalls(Vector3 p, float radius)
    {
        for (int i = balls.Count - 1; i >= 0; i--)
        {
            BallLauncher b = balls[i];
            if (b == null || !b.Launched) continue;
            Vector3 d = b.transform.position - p;
            d.y = 0f;
            if (d.sqrMagnitude < radius * radius)
            {
                balls.RemoveAt(i);
                Destroy(b.gameObject);
            }
        }
    }

    public void OnBeamCharge(Boss b)
    {
        Play(sLaunch, 0.5f);
        FloatingText.Spawn("BEAM!", b.transform.position + Vector3.up * 1.5f, new Color(1f, 0.3f, 0.6f), 7f, cam);
    }

    public void OnBeamFire(Boss b)
    {
        Play(sExplode, 1.6f);
        Shake(0.7f, 0.18f);
        chromaPulse = 0.7f;
    }

    // ビームに当たったパドル(続けて当たっても1回だけ)
    public void OnPaddleBeamed()
    {
        TakeHit("BEAM HIT!");
    }

    public void OnPaddleShot(Bullet b)
    {
        SpawnShards(b.transform.position, new Color(3f, 0.35f, 0.25f), 6);
        TakeHit("HIT!");
    }

    public void OnBulletCanceled(Bullet b)
    {
        score += 20;
        UpdateHud();
        Play(sHit, 1.6f);
        SpawnShards(b.transform.position, new Color(3f, 0.35f, 0.25f), 4);
    }

    public void OnBossHit(Boss b, Vector3 at)
    {
        AddScore(30, at);
        Play(sMetal, 0.6f);
        SpawnShards(at, Boss.Colors[stageIndex % Boss.Colors.Length], 6);
        Shake(0.12f, 0.15f);
        HitStop(0.03f);
        if (Random.value < 0.12f) SpawnPowerUp(at, false);
    }

    public void OnBossRage(Boss b)
    {
        Play(sExplode, 0.6f);
        Shake(0.5f, 0.3f);
        chromaPulse = 1f;
        FloatingText.Spawn("RAGE!", b.transform.position + Vector3.up * 1.5f, new Color(1f, 0.2f, 0.2f), 9f, cam);
    }

    public void OnBossDefeated(Boss b)
    {
        if (State != GameState.Playing) return;
        Vector3 pos = b.transform.position;
        int bonus = 1500 * (stageIndex + 1);
        Play(sExplode, 0.5f);
        Play(sExplode, 0.8f);
        Shake(0.8f, 0.6f);
        chromaPulse = 1.5f;
        SpawnShards(pos, Boss.Colors[stageIndex % Boss.Colors.Length], 30);
        SpawnShards(pos, new Color(3f, 3f, 3f), 15);
        FloatingText.Spawn("BOSS DOWN!", pos + Vector3.up * 1.5f, new Color(1f, 0.9f, 0.4f), 10f, cam);
        HitStop(0.18f);
        if (bossCircle != null) Destroy(bossCircle.gameObject);
        Destroy(b.gameObject);
        boss = null;
        StartCoroutine(StageClearRoutine(bonus));
    }

    // =========================================================
    // パワーアップ
    void SpawnPowerUp(Vector3 pos, bool guaranteedGood)
    {
        PowerType type;
        float r = Random.value;
        if (r < 0.06f && !guaranteedGood) type = PowerType.Life;
        else if (r < 0.32f) type = PowerType.Multi;
        else if (r < 0.58f) type = PowerType.Wide;
        else if (r < 0.80f) type = PowerType.Pierce;
        else type = PowerType.Slow;
        if (guaranteedGood && r < 0.12f) type = PowerType.Life;

        Color c;
        string label;
        PowerUp.Describe(type, out c, out label);

        GameObject root = new GameObject("PowerUp_" + type);
        root.transform.position = new Vector3(pos.x, 1f, pos.z);
        GameObject capsule = MakeDeco(root.transform, root.transform.position, new Vector3(0.5f, 0.55f, 0.5f), Mat(c), PrimitiveType.Capsule);
        capsule.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
        PowerUp p = root.AddComponent<PowerUp>();
        p.Setup(this, type, capsule.transform, label, c, cam);
        powerUps.Add(p);
    }

    public void CollectPowerUp(PowerUp p)
    {
        powerUps.Remove(p);
        Play(sPower, 1f);
        Color c;
        string label;
        PowerUp.Describe(p.type, out c, out label);
        FloatingText.Spawn(PowerUp.LongName(p.type), p.transform.position + Vector3.up, c, 6f, cam);
        score += 50;

        switch (p.type)
        {
            case PowerType.Multi: tripleTimer = 10f; break;
            case PowerType.Wide: wideTimer = 12f; break;
            case PowerType.Pierce: pierceTimer = 8f; break;
            case PowerType.Slow: slowTimer = 8f; break;
            case PowerType.Life: lives = Mathf.Min(9, lives + 1); break;
        }
        UpdateHud();
    }

    public void ForgetPowerUp(PowerUp p)
    {
        powerUps.Remove(p);
    }

    void ClearPowers()
    {
        wideTimer = pierceTimer = slowTimer = tripleTimer = 0f;
        foreach (PowerUp p in powerUps) if (p != null) Destroy(p.gameObject);
        powerUps.Clear();
        if (powerText != null) powerText.text = "";
    }

    // =========================================================
    // 演出
    public void Shake(float duration, float power)
    {
        if (power >= shakePower * Mathf.Clamp01(shakeTime / Mathf.Max(0.0001f, shakeDuration)))
        {
            shakeDuration = duration;
            shakeTime = duration;
            shakePower = power;
        }
    }

    // 実時間で待つ。PR動画の録画中は1コマ=1/30秒として数える(録画の速さに左右されないように)
    IEnumerator WaitReal(float seconds)
    {
        if (Demo)
        {
            int frames = Mathf.RoundToInt(seconds * DemoDirector.Fps);
            for (int i = 0; i < frames; i++) yield return null;
        }
        else yield return new WaitForSecondsRealtime(seconds);
    }

    void HitStop(float seconds)
    {
        if (hitStopping || State != GameState.Playing || Demo) return;
        StartCoroutine(HitStopRoutine(seconds));
    }

    IEnumerator HitStopRoutine(float seconds)
    {
        hitStopping = true;
        Time.timeScale = 0.02f;
        yield return new WaitForSecondsRealtime(seconds);
        if (State != GameState.Paused) Time.timeScale = 1f;
        hitStopping = false;
    }

    void SpawnShards(Vector3 pos, Color c, int count)
    {
        Material m = Mat(c);
        for (int i = 0; i < count; i++)
        {
            GameObject s = MakeDeco(null, pos + Random.insideUnitSphere * 0.3f, Vector3.one * Random.Range(0.12f, 0.25f), m);
            FxShard fx = s.AddComponent<FxShard>();
            Vector3 v = Random.insideUnitSphere * 6f;
            v.y = Mathf.Abs(v.y) + 3f;
            fx.velocity = v;
        }
    }

    void Play(AudioClip clip, float pitch)
    {
        if (clip == null || sfx == null) return;
        AudioSource s = sfx[sfxIndex];
        sfxIndex = (sfxIndex + 1) % sfx.Length;
        s.pitch = pitch;
        s.PlayOneShot(clip);
    }

    // 簡単な効果音をその場で合成する(0:サイン波 1:矩形波 2:ノイズ)
    static AudioClip Tone(string name, float f0, float f1, float dur, float vol, int wave)
    {
        const int rate = 44100;
        int n = Mathf.CeilToInt(rate * dur);
        float[] data = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            phase += Mathf.Lerp(f0, f1, t) / rate;
            float v;
            if (wave == 2) v = Random.value * 2f - 1f;
            else if (wave == 1) v = (phase % 1f) < 0.5f ? 1f : -1f;
            else v = Mathf.Sin(phase * Mathf.PI * 2f);
            float env = (1f - t) * (1f - t);
            data[i] = v * env * vol;
        }
        AudioClip clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // =========================================================
    // UI
    void UpdateHud()
    {
        if (scoreText != null)
        {
            string formattedScore = score.ToString("D5"); // スコアを5桁の文字列に変換
            scoreText.text = "<color=#66E5FF>SCORE</color> " + formattedScore;
        }
        if (livesText != null)
        {
            string hearts = "";
            for (int i = 0; i < Mathf.Max(0, lives); i++) hearts += "<color=#FF4D88>●</color>";
            livesText.text = "<color=#FF99BB>LIFE</color> " + hearts;
        }
        if (stageText != null)
            stageText.text = "STAGE " + (stageIndex + 1) + "  <color=#B48CFF>" + StageNames[stageIndex % StageNames.Length] + "</color>  <size=30>" + Difficulty.Label + "</size>";
    }

    void ShowCenter(string title, string sub)
    {
        if (rankPanel != null) rankPanel.SetActive(false);
        if (centerText != null) centerText.rectTransform.anchoredPosition = new Vector2(0, 110);
        if (centerText != null) { centerText.gameObject.SetActive(true); centerText.text = title; }
        if (subText != null) { subText.gameObject.SetActive(true); subText.text = sub; }
    }

    void HideCenter()
    {
        if (rankPanel != null) rankPanel.SetActive(false);
        if (centerText != null) centerText.gameObject.SetActive(false);
        if (subText != null) subText.gameObject.SetActive(false);
    }

    static TextMeshProUGUI MakeText(Canvas canvas, string name, Vector2 anchor, Vector2 pos, float size, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(900, 120);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = size;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.fontStyle = FontStyles.Bold;
        t.raycastTarget = false;
        t.richText = true;
        t.text = "";
        // 文字の後ろに柔らかい影をつけて、背景が明るくても読みやすくする
        Material m = t.fontMaterial;
        m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.85f));
        m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.5f);
        m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.5f);
        m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.35f);
        return t;
    }

    // =========================================================
    // マテリアル
    public static Color ColorFor(Block b)
    {
        if (b.type == BlockType.Metal) return ColMetal;
        if (b.type == BlockType.Explosive) return ColBomb;
        if (b.dropsItem) return ColItem;
        if (b.hp >= 3) return ColHp3;
        if (b.hp == 2) return ColHp2;
        return ColHp1;
    }

    public Material MaterialFor(Block b)
    {
        if (b.type == BlockType.Explosive && bombMat != null) return bombMat;
        return Mat(ColorFor(b));
    }

    public Material Mat(Color c)
    {
        Material m;
        if (matCache.TryGetValue(c, out m) && m != null) return m;
        m = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        SetMatColor(m, c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.85f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        matCache[c] = m;
        return m;
    }

    public static void SetMatColor(Material m, Color c)
    {
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c.maxColorComponent > 1f ? c * 0.6f : Color.black);
        }
    }

    // ---- 円形アリーナの床と線(エディタからも使う) ----
    public static void BuildArenaDecor(Transform root, Material floor, Material grid, Material rim, Material danger)
    {
        Vector3 c = Arena.Center;
        float y = 0.5f;
        GameObject disk = MakeDeco(root, new Vector3(c.x, y - 0.05f, c.z), new Vector3(Arena.FloorRadius * 2f, 0.05f, Arena.FloorRadius * 2f), floor, PrimitiveType.Cylinder);
        disk.name = "ArenaFloor";
        // 同心円と放射状の線
        foreach (float r in new float[] { 1.8f, 3.3f, 4.3f, 5.6f, 7.2f, 8.4f })
            MakeCircle(root, r, 0.05f, y + 0.005f, grid);
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI * 2f / 12f;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            float r0 = 1.6f, r1 = Arena.FloorRadius - 0.2f;
            GameObject line = MakeDeco(root, c + d * ((r0 + r1) * 0.5f), new Vector3(0.05f, 0.01f, r1 - r0), grid);
            line.transform.position = new Vector3(line.transform.position.x, y + 0.005f, line.transform.position.z);
            line.transform.rotation = Quaternion.LookRotation(d);
        }
        MakeCircle(root, Arena.PaddleRadius, 0.12f, y + 0.01f, rim);   // パドルの通り道
        MakeCircle(root, Arena.MissRadius, 0.16f, y + 0.01f, danger);  // ここを越えたらミス
    }

    static void MakeCircle(Transform root, float radius, float thickness, float y, Material m)
    {
        int n = Mathf.Max(24, Mathf.CeilToInt(2f * Mathf.PI * radius / 0.5f));
        float seg = 2f * Mathf.PI * radius / n * 1.05f;
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 p = Arena.Center + d * radius;
            p.y = y;
            GameObject s = MakeDeco(root, p, new Vector3(seg, 0.01f, thickness), m);
            s.transform.rotation = Quaternion.LookRotation(d);
        }
    }

    Material NewMat(Color c)
    {
        Material m = new Material(Mat(c));
        return m;
    }

    // ステージのテーマ(背景色・床・線の色・背景の飾り)
    void ApplyTheme(int index)
    {
        StageTheme.Palette p = StageTheme.Get(index);
        if (cam != null) cam.backgroundColor = p.background;
        if (floorMat != null) SetMatColor(floorMat, p.floor);
        if (gridMat != null) SetMatColor(gridMat, p.grid);
        if (rimMat != null) SetMatColor(rimMat, p.rim);
        if (themeRoot != null) Destroy(themeRoot);
        themeRoot = new GameObject("ThemeDecor");
        StageTheme.BuildDecor(this, themeRoot.transform, index);
    }

    // 手前の壁を細い「ミスライン」の形にする(エディタからも使う)
    public static void ShapeDangerLine(Transform t, float missZ)
    {
        t.localScale = new Vector3(t.localScale.x, 0.1f, 0.15f);
        t.position = new Vector3(t.position.x, 0.55f, missZ + 0.3f);
    }

    void Paint(string objName, Color c)
    {
        GameObject go = GameObject.Find(objName);
        if (go != null) Paint(go, c);
    }

    void Paint(GameObject go, Color c)
    {
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = Mat(c);
    }

    public static GameObject MakeDeco(Transform parent, Vector3 pos, Vector3 scale, Material m, PrimitiveType prim = PrimitiveType.Cube)
    {
        GameObject go = GameObject.CreatePrimitive(prim);
        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            col.enabled = false;
            if (Application.isPlaying) Destroy(col); else DestroyImmediate(col);
        }
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }
}
