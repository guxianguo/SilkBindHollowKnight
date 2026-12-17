using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HutongGames.PlayMaker;
using Modding;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilkBindHollowKnight
{
    /// <summary>
    /// Mod 配置文件（位于 Mod 文件夹下 config.json，首次启动自动生成）。
    /// </summary>
    public class ModConfig
    {
        /// <summary>是否启用过场动画替换（关闭后使用游戏原版演出）</summary>
        public bool Enabled { get; set; } = true;
        /// <summary>是否隐藏左上角 Modding API 的 Mod 列表文字</summary>
        public bool HideApiModList { get; set; } = true;
        /// <summary>是否播放缚丝音效</summary>
        public bool SoundEnabled { get; set; } = true;
        /// <summary>调试：自动在当前角色位置循环预览缚丝演出（任意场景，无需打 Boss）</summary>
        public bool DebugPreview { get; set; } = false;
        /// <summary>调试：预览缩放大小</summary>
        public float DebugPreviewScale { get; set; } = 0.42f;
        /// <summary>调试：进入最终 Boss 房间后自动演示"大黄蜂扑到 Boss 身上缚丝"过场（无需战斗）</summary>
        public bool DebugFakeCutscene { get; set; } = false;
        /// <summary>调试：进入游戏后自动跳转到最终 Boss 房间</summary>
        public bool DebugWarpToBoss { get; set; } = false;
        /// <summary>调试：是否启用 F6/F7/F9/F10 热键（默认关闭）</summary>
        public bool DebugHotkeys { get; set; } = false;
        /// <summary>调试：是否输出日志文件（%LocalLow%\Team Cherry\Hollow Knight\SilkBindHollowKnight.log）</summary>
        public bool DebugLog { get; set; } = false;
    }

    /// <summary>
    /// 空洞骑士 Mod：正常流程最终 Boss（Room_Final_Boss_Core）战中，
    /// 大黄蜂扑到 Boss 身上（Hornet Hold）时，播放《空洞骑士：丝之歌》中
    /// "获得新纹章・缚丝"的完整阶段演出与特效（来自 chapel_wanderer 的 Crest Get Shrine 过场）。
    ///
    /// 调试方式：修改 Mod 文件夹下的 config.json（DebugPreview / DebugFakeCutscene / DebugWarpToBoss /
    /// DebugHotkeys / DebugLog），默认不监听任何按键。
    /// </summary>
    public class SilkBindHollowKnight : Mod
    {
        public SilkBindHollowKnight() : base("SilkBindHollowKnight") { }

        public override string GetVersion() => "0.4.0";

        public override void Initialize()
        {
            var go = new GameObject("SilkBindController");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<BindController>();
        }
    }

    public class BindController : MonoBehaviour
    {
        private const string BossSceneName = "Room_Final_Boss_Core";

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string LogPath => Path.Combine(Application.persistentDataPath, "SilkBindHollowKnight.log");

        private ModConfig _config = new ModConfig();
        private string _configPath;

        private void Log(string s)
        {
            if (_config == null || !_config.DebugLog) return;
            try { File.AppendAllText(LogPath, s + "\n"); } catch { }
        }

        // 调试预览
        private bool _previewOn;
        private BindOverlay _previewOverlay;

        // 最终 Boss 场景缓存
        private string _sceneName;
        private Transform _bossControl;
        private Transform _hornetHold;
        private Transform _hornetDash;
        private Transform _hornetThread;
        private BindOverlay _cutsceneOverlay;
        private readonly List<Renderer> _hiddenRenderers = new List<Renderer>();
        private bool _wasHoldActive;
        private bool _wasDashActive;
        private bool _wasThreadActive;
        private bool _fakeCutsceneRunning;
        private bool _warpDone;
        private bool _fakeDone;
        private float _warpWait;
        private float _bossSceneTime;
        private float _apiTextTimer;
        private bool _apiTextHiddenLogged;

        private static bool KeyDown(UnityEngine.InputSystem.Key key)
        {
            try
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                return kb != null && kb[key].wasPressedThisFrame;
            }
            catch { return false; }
        }

        private void Awake()
        {
            LoadConfig();
            _previewOn = _config.DebugPreview;
            BindOverlay.SoundEnabled = _config.SoundEnabled;
        }

        private void LoadConfig()
        {
            try
            {
                string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                if (string.IsNullOrEmpty(dir)) dir = Application.persistentDataPath;
                _configPath = Path.Combine(dir, "config.json");
                if (!File.Exists(_configPath))
                {
                    File.WriteAllText(_configPath, JsonConvert.SerializeObject(new ModConfig(), Formatting.Indented));
                }
                else
                {
                    var loaded = JsonConvert.DeserializeObject<ModConfig>(File.ReadAllText(_configPath));
                    if (loaded != null) _config = loaded;
                }
            }
            catch
            {
                _config = new ModConfig();
            }
        }

        private void Start()
        {
            Log($"==== SilkBindHollowKnight start {DateTime.Now} config={_configPath} ====");
        }

        private void Update()
        {
            try { HideApiModList(); } catch { }

            if (_config.DebugHotkeys)
            {
                if (KeyDown(UnityEngine.InputSystem.Key.F6))
                {
                    _config.Enabled = !_config.Enabled;
                    Log($"[{DateTime.Now:HH:mm:ss}] Enabled={_config.Enabled}");
                    if (!_config.Enabled) StopCutsceneOverlay();
                }
                if (KeyDown(UnityEngine.InputSystem.Key.F7)) TogglePreview();
                if (KeyDown(UnityEngine.InputSystem.Key.F9))
                {
                    try { WarpToBossScene(); } catch (Exception e) { Log("WARP ERROR: " + e); }
                }
                if (KeyDown(UnityEngine.InputSystem.Key.F10))
                {
                    try { ForceHornetScene(); } catch (Exception e) { Log("FORCE ERROR: " + e); }
                }
            }

            try { UpdateBossScene(); } catch (Exception e) { Log("UPDATE ERROR: " + e); }
            try { UpdateDebugActions(); } catch (Exception e) { Log("DEBUG ERROR: " + e); }
            try { UpdatePreview(); } catch (Exception e) { Log("PREVIEW ERROR: " + e); }
        }

        // ---------------- 隐藏左下/左上角 Modding API 的 Mod 列表文字 ----------------

        private void HideApiModList()
        {
            if (!_config.HideApiModList) return;
            _apiTextTimer -= Time.unscaledDeltaTime;
            if (_apiTextTimer > 0f) return;
            _apiTextTimer = 0.8f;
            foreach (var mb in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
            {
                if (mb == null) continue;
                if (mb.GetType().Name == "ModVersionDraw")
                {
                    mb.enabled = false;
                    if (!_apiTextHiddenLogged)
                    {
                        _apiTextHiddenLogged = true;
                        Log($"[{DateTime.Now:HH:mm:ss}] hidden ModVersionDraw");
                    }
                }
            }
        }

        // ---------------- 配置驱动的调试功能 ----------------

        private void UpdateDebugActions()
        {
            float dt = Time.unscaledDeltaTime;
            // 调试：自动跳转到最终 Boss 房间（进入任意游戏内场景并稳定后触发一次）
            if (_config.DebugWarpToBoss && !_warpDone && _sceneName != BossSceneName
                && GameManager.instance != null && HeroController.instance != null)
            {
                _warpWait += dt;
                if (_warpWait > 1.5f)
                {
                    _warpDone = true;
                    WarpToBossScene();
                }
            }
            // 调试：进入最终 Boss 房间并等待场景稳定后自动演示过场
            if (_sceneName == BossSceneName)
            {
                _bossSceneTime += dt;
                if (_config.DebugFakeCutscene && !_fakeDone && _bossControl != null && _bossSceneTime > 2.5f)
                {
                    _fakeDone = true;
                    ForceHornetScene();
                }
            }
        }

        // ---------------- 调试预览 ----------------

        private void TogglePreview()
        {
            _previewOn = !_previewOn;
            Log($"[{DateTime.Now:HH:mm:ss}] preview={_previewOn}");
            if (!_previewOn && _previewOverlay != null)
            {
                Destroy(_previewOverlay.gameObject);
                _previewOverlay = null;
            }
        }

        private static bool HeroExists()
        {
            try
            {
                if (HeroController.instance != null) return true;
            }
            catch { }
            return GameObject.Find("Knight") != null;
        }

        private void CreatePreview()
        {
            var pos = GetHeroPosition();
            _previewOverlay = BindOverlay.Create("BindPreview");
            _previewOverlay.transform.position = pos + new Vector3(0f, 0.2f, 0f);
            _previewOverlay.SetScale(_config.DebugPreviewScale > 0.01f ? _config.DebugPreviewScale : 0.42f, 1f);
            _previewOverlay.SetSorting(0, 500);
            _previewOverlay.Refresh(0f);
            Log($"[{DateTime.Now:HH:mm:ss}] preview ON at {pos} audio {BindOverlay.AudioDebugInfo} soundEnabled={BindOverlay.SoundEnabled}");
        }

        private void UpdatePreview()
        {
            if (_config.DebugPreview) _previewOn = true;
            if (!_previewOn)
            {
                if (_previewOverlay != null)
                {
                    Destroy(_previewOverlay.gameObject);
                    _previewOverlay = null;
                }
                return;
            }
            if (!HeroExists()) return;
            if (_previewOverlay == null) CreatePreview();
            _previewOverlay.transform.position = GetHeroPosition() + new Vector3(0f, 0.2f, 0f);
        }

        private Vector3 GetHeroPosition()
        {
            try
            {
                if (HeroController.instance != null) return HeroController.instance.transform.position;
            }
            catch { }
            var go = GameObject.Find("Knight");
            if (go != null) return go.transform.position;
            return Vector3.zero;
        }

        // ---------------- 最终 Boss 过场替换 ----------------

        private void UpdateBossScene()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (scene != _sceneName)
            {
                ClearBossCache();
                _sceneName = scene;
                _bossSceneTime = 0f;
                if (scene == BossSceneName) Log($"[{DateTime.Now:HH:mm:ss}] enter boss scene {scene}");
            }
            if (_sceneName != BossSceneName) return;

            if (_bossControl == null)
            {
                var bc = GameObject.Find("Boss Control");
                if (bc == null) return;
                _bossControl = bc.transform;
                var boss = _bossControl.Find("Hollow Knight Boss");
                if (boss == null) return;
                _hornetHold = boss.Find("Hornet Hold");
                _hornetDash = boss.Find("Hornet Dash");
                _hornetThread = boss.Find("Hornet Thread");
                Log($"[{DateTime.Now:HH:mm:ss}] boss refs: hold={(_hornetHold != null)} dash={(_hornetDash != null)} thread={(_hornetThread != null)}");
            }
            if (_hornetHold == null) return;

            bool holdActive = _hornetHold.gameObject.activeInHierarchy;
            bool dashActive = _hornetDash != null && _hornetDash.gameObject.activeInHierarchy;
            bool threadActive = _hornetThread != null && _hornetThread.gameObject.activeInHierarchy;

            if (dashActive != _wasDashActive) { _wasDashActive = dashActive; Log($"[{DateTime.Now:HH:mm:ss}] Hornet Dash active={dashActive}"); }
            if (threadActive != _wasThreadActive) { _wasThreadActive = threadActive; Log($"[{DateTime.Now:HH:mm:ss}] Hornet Thread active={threadActive}"); }
            if (holdActive != _wasHoldActive)
            {
                _wasHoldActive = holdActive;
                Log($"[{DateTime.Now:HH:mm:ss}] Hornet Hold active={holdActive}");
                if (holdActive && _config.Enabled) StartCutsceneOverlay();
                else StopCutsceneOverlay();
            }

            if (holdActive && _config.Enabled && _cutsceneOverlay == null) StartCutsceneOverlay();
            if (_cutsceneOverlay != null && _hornetHold != null && _hornetHold.gameObject.activeInHierarchy)
            {
                _cutsceneOverlay.FollowCenter(_hornetHold, true);
            }
        }

        private void ClearBossCache()
        {
            StopCutsceneOverlay();
            _bossControl = null;
            _hornetHold = null;
            _hornetDash = null;
            _hornetThread = null;
            _wasHoldActive = _wasDashActive = _wasThreadActive = false;
        }

        private void StartCutsceneOverlay()
        {
            if (_cutsceneOverlay != null) return;
            var r = _hornetHold.GetComponent<Renderer>();
            Vector3 center = _hornetHold.position;
            Vector3 size = new Vector3(2f, 2.5f, 0f);
            if (r != null)
            {
                center = r.bounds.center;
                size = r.bounds.size;
            }
            Log($"[{DateTime.Now:HH:mm:ss}] START overlay holdPos={_hornetHold.position} lossyScale={_hornetHold.lossyScale} boundsCenter={center} boundsSize={size} order={(r != null ? r.sortingOrder : 0)}");

            // 隐藏原版 Hornet Hold 的渲染（保留物体激活状态给 FSM 使用）
            _hiddenRenderers.Clear();
            foreach (var rr in _hornetHold.GetComponentsInChildren<Renderer>(true))
            {
                if (rr.enabled)
                {
                    rr.enabled = false;
                    _hiddenRenderers.Add(rr);
                }
            }

            float scale = Mathf.Max(0.05f, size.y / BindOverlay.BodyHeightUnits);
            var go = new GameObject("SilkBindOverlay");
            _cutsceneOverlay = go.AddComponent<BindOverlay>();
            _cutsceneOverlay.modelOffset = Vector3.zero;
            _cutsceneOverlay.modelCenterUnits = BindOverlay.BodyCenterUnits;
            _cutsceneOverlay.SetScale(scale, _hornetHold.lossyScale.x < 0f ? -1f : 1f);
            if (r != null) _cutsceneOverlay.SetSorting(r.sortingLayerID, r.sortingOrder);
            else _cutsceneOverlay.SetSorting(0, 500);
            _cutsceneOverlay.FollowCenter(_hornetHold, true);
            _cutsceneOverlay.Refresh(0f);
            Log($"[{DateTime.Now:HH:mm:ss}] audio {BindOverlay.AudioDebugInfo} soundEnabled={BindOverlay.SoundEnabled}");
        }

        private void StopCutsceneOverlay()
        {
            bool had = _cutsceneOverlay != null || _hiddenRenderers.Count > 0;
            if (_cutsceneOverlay != null)
            {
                Destroy(_cutsceneOverlay.gameObject);
                _cutsceneOverlay = null;
            }
            foreach (var rr in _hiddenRenderers)
            {
                if (rr != null) rr.enabled = true;
            }
            _hiddenRenderers.Clear();
            if (had) Log($"[{DateTime.Now:HH:mm:ss}] STOP overlay");
        }

        // ---------------- 调试：跳转 Boss 房间 ----------------

        private void WarpToBossScene()
        {
            if (GameManager.instance == null) { Log("WARP: GameManager null"); return; }
            Log($"[{DateTime.Now:HH:mm:ss}] WARP -> {BossSceneName} from {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
            var info = new GameManager.SceneLoadInfo
            {
                SceneName = BossSceneName,
                EntryGateName = "left1",
                EntryDelay = 0f,
                HeroLeaveDirection = GlobalEnums.GatePosition.door,
                PreventCameraFadeOut = true,
                WaitForSceneTransitionCameraFade = false,
                AlwaysUnloadUnusedAssets = false,
                IsFirstLevelForPlayer = false,
                forceWaitFetch = false
            };
            GameManager.instance.BeginSceneTransition(info);
        }

        // ---------------- 调试：直接演示大黄蜂缚丝过场 ----------------

        private void ForceHornetScene()
        {
            if (_bossControl == null) { Log("FORCE: boss not loaded"); return; }
            if (_fakeCutsceneRunning) return;
            StartCoroutine(FakeHornetCutscene());
        }

        private IEnumerator FakeHornetCutscene()
        {
            _fakeCutsceneRunning = true;
            _bossControl = _bossControl ?? GameObject.Find("Boss Control")?.transform;
            var bossGo = _bossControl != null ? _bossControl.Find("Hollow Knight Boss") : null;
            if (bossGo == null) { Log("FAKE: boss missing"); _fakeCutsceneRunning = false; yield break; }
            if (!bossGo.gameObject.activeSelf) bossGo.gameObject.SetActive(true);

            var disabledFsms = new List<PlayMakerFSM>();
            foreach (var f in bossGo.GetComponentsInChildren<PlayMakerFSM>(true))
            {
                if (f.enabled) { f.enabled = false; disabledFsms.Add(f); }
            }
            var disabledCols = new List<Collider2D>();
            foreach (var c in bossGo.GetComponentsInChildren<Collider2D>(true))
            {
                if (c.enabled) { c.enabled = false; disabledCols.Add(c); }
            }
            var rb2d = bossGo.GetComponent<Rigidbody2D>();
            bool rbWasSim = rb2d != null && rb2d.simulated;
            if (rb2d != null) rb2d.simulated = false;
            yield return null;

            Vector3 hero = GetHeroPosition();
            float side = hero.x <= bossGo.position.x ? -1f : 1f;
            Vector3 bossPos = new Vector3(hero.x - side * 2.6f, hero.y + 1.9f, bossGo.position.z);
            bossGo.position = bossPos;
            bossGo.localScale = new Vector3(side * -1f, 1f, 1f);

            var bossAnim = bossGo.GetComponent<tk2dSpriteAnimator>();
            if (bossAnim != null) bossAnim.Play("Hornet Scene Collapsed");

            var holdGo = bossGo.Find("Hornet Hold");
            var threadGo = bossGo.Find("Hornet Thread");
            var dashGo = bossGo.Find("Hornet Dash");

            if (dashGo != null)
            {
                var dashAnim = dashGo.GetComponent<tk2dSpriteAnimator>();
                dashGo.gameObject.SetActive(true);
                if (dashAnim != null) dashAnim.Play("Hornet Dash");
                Vector3 from = bossPos + new Vector3(side * 2.6f, 1.2f, -0.01f);
                Vector3 to = bossPos + new Vector3(-side * 0.2f, 0.4f, -0.01f);
                float t = 0f;
                while (t < 1f)
                {
                    t += Time.deltaTime / 0.25f;
                    dashGo.position = Vector3.Lerp(from, to, Mathf.Clamp01(t));
                    yield return null;
                }
                dashGo.gameObject.SetActive(false);
            }

            if (threadGo != null)
            {
                var ta = threadGo.GetComponent<tk2dSpriteAnimator>();
                threadGo.gameObject.SetActive(true);
                if (ta != null) ta.Play("Hornet Thread");
            }
            if (holdGo != null)
            {
                var ha = holdGo.GetComponent<tk2dSpriteAnimator>();
                holdGo.gameObject.SetActive(true);
                if (ha != null) ha.Play("Hornet Hold");
            }
            Log($"[{DateTime.Now:HH:mm:ss}] FAKE cutscene start (bossPos={bossPos})");
            yield return new WaitForSeconds(8f);

            if (holdGo != null) holdGo.gameObject.SetActive(false);
            if (threadGo != null) threadGo.gameObject.SetActive(false);
            if (rb2d != null) rb2d.simulated = rbWasSim;
            foreach (var c in disabledCols) { if (c != null) c.enabled = true; }
            foreach (var f in disabledFsms) { if (f != null) f.enabled = true; }
            bossGo.gameObject.SetActive(false);
            Log($"[{DateTime.Now:HH:mm:ss}] FAKE cutscene end");
            _fakeCutsceneRunning = false;
        }
    }

    /// <summary>
    /// 丝之歌"获得新纹章・缚丝"演出叠加层：
    /// 站立祈祷姿态（Crest Get Hornet: Stab Land）+ 起手闪光（Stab Effect）+ 环绕丝线（Bind Silk）
    /// + 爆发闪光（Bind Flash）+ 程序化光晕/光柱/丝尘粒子 + 全屏白闪。
    /// </summary>
    public class BindOverlay : MonoBehaviour
    {
        private class Clip
        {
            public string name;
            public float fps;
            public int loopStart;
            public int wrap; // 0=Once, 1=LoopSection
            public float offX, offY;
            public float scaleX, scaleY;
            public List<Sprite> sprites = new List<Sprite>();
            public SpriteRenderer sr;
            public int orderOffset;
        }

        private static List<Clip> _template;
        private static Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>();
        private static Sprite _glowSprite, _dotSprite, _beamSprite, _whiteSprite;
        private const float Ppu = 64f;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // 音效（来自丝之歌纹章神龛缚丝过场：Hornet_attack_large 随机语音、boss_final_hit 命中声、w_big 爆发声、最终缚丝 d1~d4 重音；四次缚丝逐级增强）
        public static bool SoundEnabled = true;
        public static string AudioDebugInfo = "not loaded";
        private static AudioClip _hitClip;
        private static AudioClip[] _gruntClips;
        private static AudioClip[] _burstClips;
        private static bool _audioLoaded;
        private static AudioClip[] _finalClips;
        private static int _lastGruntIdx = -1, _lastBurstIdx = -1, _lastFinalIdx = -1;
        private int _cycleSeq;
        private int _curStep;
        private AudioSource _audio;
        private AudioSource _burstAudio;

        // 来自 manifest CONST：Stab Land 世界包围盒 高 3.328125、中心 Y -0.10155（丝之歌单位）
        public const float BodyHeightUnits = 3.328125f;
        public const float BodyCenterUnits = -0.10155f;

        // 阶段时间（对应丝之歌神龛缚丝：Bind Silk 34帧@28.333fps≈1.2s → 爆发 0.2s → 停顿）
        private const float BindDur = 1.2f;
        private const float BurstDur = 0.2f;
        private const float RestDur = 0.8f;
        private const float Cycle = BindDur + BurstDur + RestDur;

        public Vector3 modelOffset;
        public float modelCenterUnits;
        private float _scale = 1f;
        private float _flip = 1f;
        private float _age;
        private int _lastCycle = -1;
        private float _burstFlashCooldown;

        private readonly List<Clip> _clips = new List<Clip>();
        private Clip _body, _silk, _rays, _flash;
        private SpriteRenderer _glowSr, _beamSr, _screenSr;
        private GameObject _screenGo;
        private float _flashAlpha;
        private readonly List<SpriteRenderer> _dots = new List<SpriteRenderer>();
        private readonly float[] _dotSeed = new float[18];
        private float _glowBaseAlpha;

        public static BindOverlay Create(string name)
        {
            var go = new GameObject(name);
            return go.AddComponent<BindOverlay>();
        }

        private void Awake()
        {
            if (_template == null)
            {
                _template = LoadTemplate();
                EnsureProceduralSprites();
            }
            EnsureAudio();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            _audio.loop = false;
            _audio.volume = 1f;
            _burstAudio = gameObject.AddComponent<AudioSource>();
            _burstAudio.playOnAwake = false;
            _burstAudio.spatialBlend = 0f;
            _burstAudio.loop = false;
            _burstAudio.volume = 1f;
            BuildLayers();
        }

        public void SetScale(float scale, float flipX)
        {
            _scale = scale;
            _flip = flipX < 0f ? -1f : 1f;
            transform.localScale = new Vector3(_scale * _flip, _scale, 1f);
        }

        public void SetSorting(int layerId, int order)
        {
            foreach (var l in _clips)
                if (l.sr != null) { l.sr.sortingLayerID = layerId; l.sr.sortingOrder = order + l.orderOffset; }
            if (_glowSr != null) { _glowSr.sortingLayerID = layerId; _glowSr.sortingOrder = order + 1; }
            if (_beamSr != null) { _beamSr.sortingLayerID = layerId; _beamSr.sortingOrder = order + 7; }
            if (_screenSr != null) { _screenSr.sortingLayerID = layerId; _screenSr.sortingOrder = order + 30000; }
            foreach (var d in _dots)
                if (d != null) { d.sortingLayerID = layerId; d.sortingOrder = order + 2; }
        }

        private void OnDestroy()
        {
            if (_screenGo != null) Destroy(_screenGo);
        }

        public void Refresh(float t)
        {
            _age = t;
            UpdateLayers();
        }

        public void FollowCenter(Transform target, bool offsetCenter)
        {
            var r = target.GetComponent<Renderer>();
            Vector3 center = target.position;
            if (r != null) center = r.bounds.center;
            Vector3 p = center + modelOffset;
            if (offsetCenter) p.y -= _scale * modelCenterUnits;
            p.z = target.position.z;
            transform.position = p;
            transform.localScale = new Vector3(_scale * _flip, _scale, 1f);
        }

        private void BuildLayers()
        {
            transform.localScale = new Vector3(_scale * _flip, _scale, 1f);
            foreach (var src in _template)
            {
                var l = new Clip
                {
                    name = src.name, fps = src.fps, loopStart = src.loopStart, wrap = src.wrap,
                    offX = src.offX, offY = src.offY, scaleX = src.scaleX, scaleY = src.scaleY,
                    sprites = new List<Sprite>(src.sprites)
                };
                int order = 0;
                if (l.name == "body") order = 3;
                else if (l.name == "silk") order = 4;
                else if (l.name == "rays") order = 5;
                else if (l.name == "flash") order = 6;
                l.orderOffset = order;
                var child = new GameObject("clip_" + l.name);
                child.transform.SetParent(transform, false);
                child.transform.localPosition = new Vector3(l.offX, l.offY, 0f);
                child.transform.localScale = new Vector3(l.scaleX, l.scaleY, 1f);
                var sr = child.AddComponent<SpriteRenderer>();
                sr.color = Color.white;
                l.sr = sr;
                _clips.Add(l);
                if (l.name == "body") _body = l;
                else if (l.name == "silk") _silk = l;
                else if (l.name == "rays") _rays = l;
                else if (l.name == "flash") _flash = l;
            }

            // 光晕（身体后方）
            var glowGo = new GameObject("glow");
            glowGo.transform.SetParent(transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            _glowSr = glowGo.AddComponent<SpriteRenderer>();
            _glowSr.sprite = _glowSprite;
            _glowSr.color = new Color(1f, 1f, 1f, 0f);

            // 竖直光柱
            var beamGo = new GameObject("beam");
            beamGo.transform.SetParent(transform, false);
            beamGo.transform.localPosition = new Vector3(-0.05f, 1.0f, 0f);
            beamGo.transform.localScale = new Vector3(3.6f, 4.2f, 1f);
            _beamSr = beamGo.AddComponent<SpriteRenderer>();
            _beamSr.sprite = _beamSprite;
            _beamSr.color = new Color(1f, 0.98f, 0.95f, 0f);

            // 全屏白闪（独立物体，不随根缩放，跟随摄像机）
            _screenGo = new GameObject("screen_flash");
            _screenSr = _screenGo.AddComponent<SpriteRenderer>();
            _screenSr.sprite = _whiteSprite;
            _screenSr.color = new Color(1f, 1f, 1f, 0f);

            // 丝尘粒子
            var rnd = new System.Random(20261217);
            for (int i = 0; i < _dotSeed.Length; i++)
            {
                _dotSeed[i] = (float)rnd.NextDouble();
                var dgo = new GameObject("dot" + i);
                dgo.transform.SetParent(transform, false);
                var dsr = dgo.AddComponent<SpriteRenderer>();
                dsr.sprite = _dotSprite;
                dsr.color = new Color(1f, 1f, 1f, 0f);
                _dots.Add(dsr);
            }
            UpdateLayers();
        }

        private int LoopSectionIndex(int frameCount, int loopStart, float t, float fps)
        {
            int idx = Mathf.FloorToInt(t * fps);
            if (idx < 0) idx = 0;
            if (idx < frameCount) return idx;
            int len = frameCount - loopStart;
            if (len <= 0) return frameCount - 1;
            return loopStart + (idx - frameCount) % len;
        }

        private int OnceIndex(int frameCount, float t, float fps)
        {
            int idx = Mathf.FloorToInt(t * fps);
            if (idx < 0) idx = 0;
            return Mathf.Min(idx, frameCount - 1);
        }

        private void Update()
        {
            _age += Time.unscaledDeltaTime;
            UpdateLayers();
        }

        private void UpdateLayers()
        {
            float age = _age;
            int cycleIdx = Mathf.FloorToInt(age / Cycle);
            float cyc = age - cycleIdx * Cycle;
            bool inBind = cyc < BindDur;
            bool inBurst = cyc >= BindDur && cyc < BindDur + BurstDur;
            bool inRest = cyc >= BindDur + BurstDur;
            float burstT = cyc - BindDur;

            // 每个新周期：起手音效（丝之歌 Bind 状态：Hornet_attack_large 随机语音 + boss_final_hit）
            // 过场动画一轮共缚丝 4 下：前 3 下普通逐级增强，第 4 下为最终缚丝重音，每次随机不重复
            if (cycleIdx != _lastCycle)
            {
                _lastCycle = cycleIdx;
                _burstFlashCooldown = 0f;
                _curStep = _cycleSeq % 4;
                _cycleSeq++;
                PlayCycleStartSound(_curStep);
            }
            // 爆发瞬间：全屏白闪 + 爆发音效（普通：w_big 随机；最终：d1~d4 重音）
            if (inBurst && burstT < 0.08f && _burstFlashCooldown <= 0f)
            {
                _burstFlashCooldown = 1f;
                _flashAlpha = 0.85f;
                PlayBurstSound(_curStep);
            }
            if (_flashAlpha > 0f) _flashAlpha = Mathf.Max(0f, _flashAlpha - Time.unscaledDeltaTime * 3.0f);
            if (_screenSr != null)
            {
                _screenSr.color = new Color(1f, 1f, 1f, _flashAlpha);
                var cam = Camera.main;
                if (cam != null)
                {
                    float h = cam.orthographicSize * 2f * 1.3f;
                    float w = h * cam.aspect;
                    _screenGo.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, transform.position.z);
                    _screenGo.transform.localScale = new Vector3(w * 8f, h * 8f, 1f);
                }
            }

            // 身体：Stab Land（先落地 2 帧，再循环跪姿）
            if (_body != null && _body.sr != null && _body.sprites.Count > 0)
            {
                int idx = LoopSectionIndex(_body.sprites.Count, _body.loopStart, age, _body.fps);
                _body.sr.sprite = _body.sprites[Mathf.Clamp(idx, 0, _body.sprites.Count - 1)];
            }

            // 环绕丝线：每周期起手时播放一次 Bind Silk（1.2s）
            if (_silk != null && _silk.sr != null)
            {
                bool vis = inBind && _silk.sprites.Count > 0;
                _silk.sr.enabled = vis;
                if (vis)
                {
                    int idx = OnceIndex(_silk.sprites.Count, cyc, _silk.fps);
                    _silk.sr.sprite = _silk.sprites[idx];
                }
            }

            // 起手闪光射线：每周期开头 0.3s
            if (_rays != null && _rays.sr != null)
            {
                bool vis = inBind && cyc < 0.32f && _rays.sprites.Count > 0;
                _rays.sr.enabled = vis;
                if (vis)
                {
                    int idx = OnceIndex(_rays.sprites.Count, cyc, _rays.fps);
                    _rays.sr.sprite = _rays.sprites[idx];
                }
            }

            // 爆发白色闪光：Bind Flash（0.2s）
            if (_flash != null && _flash.sr != null)
            {
                bool vis = inBurst && _flash.sprites.Count > 0;
                _flash.sr.enabled = vis;
                if (vis)
                {
                    int idx = OnceIndex(_flash.sprites.Count, burstT, _flash.fps);
                    _flash.sr.sprite = _flash.sprites[idx];
                }
            }

            // 光晕
            if (_glowSr != null)
            {
                float a;
                float sc;
                if (inBind)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(age * 11f);
                    a = 0.20f + 0.10f * pulse + 0.25f * Mathf.Clamp01(1f - cyc / 0.25f);
                    sc = 2.2f + 0.25f * pulse;
                }
                else if (inBurst)
                {
                    float k = 1f - burstT / BurstDur;
                    a = 0.35f + 0.45f * k;
                    sc = 2.6f + 1.6f * (1f - k);
                }
                else
                {
                    a = 0.10f;
                    sc = 2.0f;
                }
                _glowSr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                _glowSr.transform.localScale = new Vector3(sc, sc, 1f);
            }

            // 光柱：起手 & 爆发时短暂亮起
            if (_beamSr != null)
            {
                float a = 0f;
                if (inBind && cyc < 0.30f) a = (1f - cyc / 0.30f) * 0.9f;
                else if (inBurst) a = Mathf.Clamp01(1f - burstT / BurstDur) * 0.95f;
                _beamSr.color = new Color(1f, 0.98f, 0.95f, a);
            }

            // 丝尘粒子
            float dustFactor = inBind ? 1f : (inBurst ? 0.8f : 0.35f);
            for (int i = 0; i < _dots.Count; i++)
            {
                float seed = _dotSeed[i];
                float period = 1.3f + seed * 0.9f;
                float ph = (age / period + seed * 5f) % 1f;
                float dir = seed < 0.5f ? -1f : 1f;
                float x = dir * (0.15f + 1.3f * Mathf.Abs(Mathf.Sin(seed * 23.7f + i))) * (0.4f + ph * 0.9f);
                float y = 0.5f + ph * 2.8f + 0.3f * Mathf.Sin(age * 2f + seed * 10f);
                float alpha = Mathf.Sin(ph * Mathf.PI) * (0.45f + 0.35f * seed) * dustFactor;
                float size = 0.22f + 0.35f * seed;
                var tr = _dots[i].transform;
                tr.localPosition = new Vector3(x, y, 0f);
                tr.localScale = new Vector3(size, size, 1f);
                _dots[i].color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
        }

        // ---------------- 音效 ----------------

        private static void EnsureAudio()
        {
            if (_audioLoaded) return;
            _audioLoaded = true;
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                _hitClip = LoadWavClip(asm, "stab_hit.wav");
                _gruntClips = LoadClips(asm, "grunt_", 8);
                _burstClips = LoadClips(asm, "burst_", 9);
                _finalClips = LoadClips(asm, "final_", 4);
            }
            catch { }
            AudioDebugInfo = $"hit={(_hitClip != null ? _hitClip.length.ToString("0.00", Inv) : "null")} grunts={CountClips(_gruntClips)}/{(_gruntClips != null ? _gruntClips.Length : 0)} bursts={CountClips(_burstClips)}/{(_burstClips != null ? _burstClips.Length : 0)} finals={CountClips(_finalClips)}/{(_finalClips != null ? _finalClips.Length : 0)}";
        }

        private static AudioClip[] LoadClips(Assembly asm, string prefix, int count)
        {
            var arr = new AudioClip[count];
            for (int i = 0; i < count; i++) arr[i] = LoadWavClip(asm, prefix + i + ".wav");
            return arr;
        }

        // 随机取一个与上次不同的索引，保证每次缚丝音效不重复
        private static int NextIndex(int count, int last)
        {
            if (count <= 1) return 0;
            int idx = UnityEngine.Random.Range(0, count);
            if (last >= 0 && idx == last) idx = (idx + UnityEngine.Random.Range(1, count)) % count;
            return idx;
        }

        private static int CountClips(AudioClip[] clips)
        {
            if (clips == null) return 0;
            int n = 0;
            foreach (var c in clips) if (c != null) n++;
            return n;
        }

        private void PlayCycleStartSound(int step)
        {
            if (!SoundEnabled || _audio == null) return;
            try
            {
                // step 0/1/2 为前三次普通缚丝，step 3 为最终缚丝：音量与音高逐次递增
                float lvl = step / 3f;
                if (_gruntClips != null && _gruntClips.Length > 0)
                {
                    int gi = NextIndex(_gruntClips.Length, _lastGruntIdx);
                    _lastGruntIdx = gi;
                    var g = _gruntClips[gi];
                    if (g != null)
                    {
                        _audio.Stop();
                        _audio.pitch = Mathf.Lerp(0.95f, 1.05f, lvl) * UnityEngine.Random.Range(0.98f, 1.02f);
                        _audio.PlayOneShot(g, Mathf.Lerp(0.68f, 0.95f, lvl));
                    }
                }
                if (_hitClip != null)
                {
                    _audio.pitch = Mathf.Lerp(0.92f, 1.10f, lvl) * UnityEngine.Random.Range(0.96f, 1.04f);
                    _audio.PlayOneShot(_hitClip, Mathf.Lerp(0.72f, 1f, lvl));
                }
            }
            catch { }
        }

        private void PlayBurstSound(int step)
        {
            if (!SoundEnabled || _burstAudio == null) return;
            try
            {
                if (step >= 3)
                {
                    // 最终缚丝（丝之歌 Final Bind Burst）：播放 d1~d4 重音
                    if (_finalClips != null && _finalClips.Length > 0)
                    {
                        int fi = NextIndex(_finalClips.Length, _lastFinalIdx);
                        _lastFinalIdx = fi;
                        var f = _finalClips[fi];
                        if (f != null)
                        {
                            _burstAudio.pitch = UnityEngine.Random.Range(0.97f, 1.03f);
                            _burstAudio.PlayOneShot(f, 1f);
                        }
                    }
                }
                else
                {
                    // 普通缚丝（丝之歌 Bind Burst）：播放 w_big 随机音效，随阶段递增
                    if (_burstClips != null && _burstClips.Length > 0)
                    {
                        int bi = NextIndex(_burstClips.Length, _lastBurstIdx);
                        _lastBurstIdx = bi;
                        var c = _burstClips[bi];
                        if (c != null)
                        {
                            float lvl = step / 2f; // 0、0.5、1
                            _burstAudio.pitch = Mathf.Lerp(0.94f, 1f, lvl) * UnityEngine.Random.Range(0.98f, 1.02f);
                            _burstAudio.PlayOneShot(c, Mathf.Lerp(0.72f, 0.9f, lvl));
                        }
                    }
                }
            }
            catch { }
        }

        private static AudioClip LoadWavClip(Assembly asm, string res)
        {
            using (var s = asm.GetManifestResourceStream(res))
            {
                if (s == null) return null;
                var bytes = new byte[s.Length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int n = s.Read(bytes, read, bytes.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
                int channels = 1;
                int freq = 44100;
                int dataOffset = -1;
                int dataLen = 0;
                int pos = 12;
                while (pos + 8 <= bytes.Length)
                {
                    string id = Encoding.ASCII.GetString(bytes, pos, 4);
                    int size = BitConverter.ToInt32(bytes, pos + 4);
                    if (id == "fmt ")
                    {
                        channels = BitConverter.ToInt16(bytes, pos + 10);
                        freq = BitConverter.ToInt32(bytes, pos + 12);
                    }
                    else if (id == "data")
                    {
                        dataOffset = pos + 8;
                        dataLen = Mathf.Min(size, bytes.Length - dataOffset);
                        break;
                    }
                    pos += 8 + size + (size & 1);
                }
                if (dataOffset < 0 || dataLen <= 0 || channels <= 0) return null;
                int sampleCount = dataLen / 2;
                int frameCount = sampleCount / channels;
                var data = new float[frameCount * channels];
                for (int i = 0; i < data.Length; i++)
                {
                    data[i] = BitConverter.ToInt16(bytes, dataOffset + i * 2) / 32768f;
                }
                var clip = AudioClip.Create(res, frameCount, channels, freq, false);
                clip.SetData(data, 0);
                return clip;
            }
        }

        // ---------------- 资源加载 ----------------

        private static List<Clip> LoadTemplate()
        {
            var result = new List<Clip>();
            var asm = Assembly.GetExecutingAssembly();
            string manifestText;
            using (var s = asm.GetManifestResourceStream("manifest.txt"))
            using (var rd = new StreamReader(s))
                manifestText = rd.ReadToEnd();
            var clipsByName = new Dictionary<string, Clip>();
            foreach (var raw in manifestText.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                var parts = line.Split('|');
                if (parts[0] == "CLIP")
                {
                    var l = new Clip
                    {
                        name = parts[1],
                        fps = float.Parse(parts[2], Inv),
                        loopStart = int.Parse(parts[3], Inv),
                        wrap = int.Parse(parts[4], Inv),
                        offX = float.Parse(parts[5], Inv),
                        offY = float.Parse(parts[6], Inv),
                        scaleX = float.Parse(parts[7], Inv),
                        scaleY = float.Parse(parts[8], Inv)
                    };
                    clipsByName[l.name] = l;
                    result.Add(l);
                }
                else if (parts[0] == "FRAME")
                {
                    var l = clipsByName[parts[1]];
                    string res = parts[2];
                    float minX = float.Parse(parts[3], Inv);
                    float minY = float.Parse(parts[4], Inv);
                    int w = int.Parse(parts[5], Inv);
                    int h = int.Parse(parts[6], Inv);
                    var tex = GetTexture(asm, res);
                    float pivotPxX = -minX * Ppu;
                    float pivotPxY = -minY * Ppu;
                    var pivot = new Vector2(pivotPxX / w, pivotPxY / h);
                    var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, Ppu, 0, SpriteMeshType.FullRect);
                    sprite.name = res;
                    l.sprites.Add(sprite);
                }
            }
            return result;
        }

        private static Texture2D GetTexture(Assembly asm, string res)
        {
            if (_texCache.TryGetValue(res, out var t)) return t;
            using (var s = asm.GetManifestResourceStream(res))
            {
                if (s == null) throw new Exception("missing embedded resource: " + res);
                var bytes = new byte[s.Length];
                s.Read(bytes, 0, bytes.Length);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.LoadImage(bytes, false);
                tex.filterMode = FilterMode.Bilinear;
                _texCache[res] = tex;
                return tex;
            }
        }

        private static void EnsureProceduralSprites()
        {
            if (_glowSprite != null) return;
            // 柔光晕
            int gs = 64;
            var gtex = new Texture2D(gs, gs, TextureFormat.RGBA32, false);
            var gpix = new Color32[gs * gs];
            for (int y = 0; y < gs; y++)
            for (int x = 0; x < gs; x++)
            {
                float dx = (x + 0.5f) / gs - 0.5f, dy = (y + 0.5f) / gs - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                gpix[y * gs + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            gtex.SetPixels32(gpix); gtex.Apply(); gtex.filterMode = FilterMode.Bilinear;
            _glowSprite = Sprite.Create(gtex, new Rect(0, 0, gs, gs), new Vector2(0.5f, 0.5f), Ppu, 0, SpriteMeshType.FullRect);
            _glowSprite.name = "glow";

            // 小光点
            int ds = 16;
            var dtex = new Texture2D(ds, ds, TextureFormat.RGBA32, false);
            var dpix = new Color32[ds * ds];
            for (int y = 0; y < ds; y++)
            for (int x = 0; x < ds; x++)
            {
                float dx = (x + 0.5f) / ds - 0.5f, dy = (y + 0.5f) / ds - 0.5f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2f);
                dpix[y * ds + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
            }
            dtex.SetPixels32(dpix); dtex.Apply(); dtex.filterMode = FilterMode.Bilinear;
            _dotSprite = Sprite.Create(dtex, new Rect(0, 0, ds, ds), new Vector2(0.5f, 0.5f), Ppu, 0, SpriteMeshType.FullRect);
            _dotSprite.name = "dot";

            // 竖直光柱：水平中间亮、竖直中部亮两端淡
            int bw = 16, bh = 128;
            var btex = new Texture2D(bw, bh, TextureFormat.RGBA32, false);
            var bpix = new Color32[bw * bh];
            for (int y = 0; y < bh; y++)
            for (int x = 0; x < bw; x++)
            {
                float nx = ((x + 0.5f) / bw) * 2f - 1f;
                float ny = ((y + 0.5f) / bh) * 2f - 1f;
                float ax = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(nx)), 3f);
                float ay = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(ny)), 1.2f);
                float a = Mathf.Clamp01(ax * ay);
                bpix[y * bw + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            btex.SetPixels32(bpix); btex.Apply(); btex.filterMode = FilterMode.Bilinear;
            _beamSprite = Sprite.Create(btex, new Rect(0, 0, bw, bh), new Vector2(0.5f, 0.5f), Ppu, 0, SpriteMeshType.FullRect);
            _beamSprite.name = "beam";

            // 纯白 8x8（ppu=64，Sprite 尺寸 0.125 单位；使用时按 8 单位缩放系数换算）
            var wtex = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            var wpix = new Color32[64];
            for (int i = 0; i < 64; i++) wpix[i] = new Color32(255, 255, 255, 255);
            wtex.SetPixels32(wpix); wtex.Apply();
            _whiteSprite = Sprite.Create(wtex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 64f, 0, SpriteMeshType.FullRect);
            _whiteSprite.name = "white";
        }
    }
}
