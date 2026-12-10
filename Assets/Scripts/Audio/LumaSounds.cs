using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Luma.Audio
{
    /// Plays the looping game sounds that aren't in the FMOD Studio project yet:
    ///   walking on grass  - while the local player walks
    ///   skateboard        - while the local player skates
    ///   talking           - while the tutorial dialogue is typing its text
    /// Unity audio is disabled in this project, so the sounds are played through FMOD's core API.
    /// The files live in Resources/Audio/Luma as .bytes (WAV data). Creates itself at startup, nothing to place in a scene.
    public class LumaSounds : MonoBehaviour
    {
        public const string ResourceFolder = "Audio/Luma/";

        [Range(0f, 1f)] public float walkVolume = 0.9f;
        [Range(0f, 1f)] public float skateVolume = 0.8f;
        [Range(0f, 1f)] public float talkVolume = 0.6f;
        [Tooltip("Seconds to fade in/out.")] public float fadeTime = 0.12f;

        LoopSound _walk, _skate, _talk;
        WorldMovement _movement;

        public static LumaSounds Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("[LumaSounds]");
            DontDestroyOnLoad(go);
            go.AddComponent<LumaSounds>();
        }

        void Awake()
        {
            Instance = this;
            _walk = new LoopSound("walking_on_grass");
            _skate = new LoopSound("skateboard_stone");
            _talk = new LoopSound("talking");
        }

        void OnDestroy()
        {
            // on quit FMOD may already be gone; touching it then would start it up again
            if (FMODUnity.RuntimeManager.IsInitialized) { _walk?.Release(); _skate?.Release(); _talk?.Release(); }
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            bool walking = false, skating = false;
            var movement = LocalMovement();
            if (movement != null && movement.IsMoving)
            {
                skating = movement.IsSkating;
                walking = !skating;
            }
            // the grass loop already has footsteps in it, so the FMOD step event would double them
            if (movement != null) movement.UseFootstepEvent = !_walk.IsLoaded;

            var dialogue = TutorialDialogue.Instance;
            bool talking = dialogue != null && dialogue.IsTyping;

            float dt = Time.unscaledDeltaTime;
            _walk.Tick(walking, walkVolume, fadeTime, dt, restartOnStart: true);
            _skate.Tick(skating, skateVolume, fadeTime, dt, restartOnStart: false);
            _talk.Tick(talking, talkVolume, fadeTime, dt, restartOnStart: false);
        }

        WorldMovement LocalMovement()
        {
            var service = PlayerService.Instance;
            var player = service != null ? service.LocalPlayer : null;
            if (player == null) { _movement = null; return null; }
            if (_movement == null || _movement.gameObject != player.gameObject)
                _movement = player.GetComponent<WorldMovement>();
            return _movement;
        }

        /// One looping FMOD sound that fades in while 'on' and pauses when faded out.
        class LoopSound
        {
            readonly string _name;
            FMOD.Sound _sound;
            FMOD.Channel _channel;
            bool _loaded, _failed, _playing;
            float _volume;

            public LoopSound(string name) { _name = name; }

            public bool IsLoaded { get { EnsureLoaded(); return _loaded; } }

            void EnsureLoaded()
            {
                if (_loaded || _failed) return;
                var asset = Resources.Load<TextAsset>(ResourceFolder + _name);
                if (asset == null) { _failed = true; Debug.LogWarning("[LumaSounds] Missing sound Resources/" + ResourceFolder + _name); return; }
                var data = asset.bytes;
                var info = new FMOD.CREATESOUNDEXINFO();
                info.cbsize = Marshal.SizeOf(typeof(FMOD.CREATESOUNDEXINFO));
                info.length = (uint)data.Length;
                var result = FMODUnity.RuntimeManager.CoreSystem.createSound(
                    data, FMOD.MODE.OPENMEMORY | FMOD.MODE.CREATESAMPLE | FMOD.MODE.LOOP_NORMAL | FMOD.MODE._2D, ref info, out _sound);
                Resources.UnloadAsset(asset);
                if (result != FMOD.RESULT.OK) { _failed = true; Debug.LogWarning("[LumaSounds] Could not load " + _name + ": " + result); return; }
                _loaded = true;
            }

            public void Tick(bool on, float maxVolume, float fade, float dt, bool restartOnStart)
            {
                if (!on && !_playing) return;
                EnsureLoaded();
                if (!_loaded) return;

                if (on && !_playing)
                {
                    if (!ChannelAlive())
                    {
                        FMODUnity.RuntimeManager.CoreSystem.getMasterChannelGroup(out var master);
                        FMODUnity.RuntimeManager.CoreSystem.playSound(_sound, master, true, out _channel);
                    }
                    else if (restartOnStart) _channel.setPosition(0, FMOD.TIMEUNIT.MS);
                    _channel.setVolume(_volume);
                    _channel.setPaused(false);
                    _playing = true;
                }

                float target = on ? maxVolume : 0f;
                float step = fade > 0f ? dt / fade * Mathf.Max(maxVolume, 0.01f) : 1f;
                _volume = Mathf.MoveTowards(_volume, target, step);
                if (!ChannelAlive()) { _playing = false; _volume = 0f; return; }
                _channel.setVolume(_volume);

                if (!on && _volume <= 0f)
                {
                    _channel.setPaused(true);
                    _playing = false;
                }
            }

            bool ChannelAlive()
            {
                if (!_channel.hasHandle()) return false;
                return _channel.isPlaying(out bool isPlaying) == FMOD.RESULT.OK && isPlaying;
            }

            public void Release()
            {
                if (_channel.hasHandle()) _channel.stop();
                if (_loaded) _sound.release();
                _loaded = false; _playing = false;
            }
        }
    }
}
