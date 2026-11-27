#if UNITY_EDITOR && SATURA_SPACE
using System.Collections;
using SaturaSpace;
using UnityEngine;

namespace Rubble
{
    public static class RubbleHandles
    {
        static Game G => Game.I;

        [SaturaHandle("Starts the game from the title screen")]
        public static string StartGame() { G.StartGame(); return State(); }

        [SaturaHandle("Jumps to a stage (0-based) and builds it with the intro")]
        public static string GoStage(int stage) { if (G.state == GameState.Title) G.StartGame(); G.stage = stage; G.NextStage(false); return State(); }

        [SaturaHandle("Turns the autopilot on or off")]
        public static string Bot(bool on) { G.bot = on; return State(); }

        [SaturaHandle("Fires the loaded ball with yaw/pitch in degrees (only in the Aim state)")]
        public static string Fire(float yaw, float pitch) { G.SetAim(yaw, pitch); G.Fire(); return State(); }

        [SaturaHandle("Waits real seconds or until the state matches (Title, Intro, Aim, Flying, Settle, Result or any)")]
        public static IEnumerator Wait(float seconds, string until)
        {
            float end = Game.clock + seconds;
            while (Game.clock < end)
            {
                if (until != "any" && G.state.ToString() == until) break;
                yield return null;
            }
            yield return State();
        }

        [SaturaHandle("Starts filming the game camera with UI to numbered JPGs in dir at fps, size w x h")]
        public static string RecStart(string dir, int fps, int w, int h) { FrameRecorder.Begin(dir, fps, w, h); return "recording " + dir; }

        [SaturaHandle("Saves one frame of the game camera with UI as a JPG")]
        public static string Snap(string path)
        {
            var cam = G.cam; var canvas = G.GetComponentInChildren<Canvas>() ?? Object.FindFirstObjectByType<Canvas>();
            var rt = new RenderTexture(540, 960, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 0.6f;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            RenderTexture.active = rt;
            var tex = new Texture2D(540, 960, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 540, 960), 0, 0); tex.Apply(); RenderTexture.active = null;
            System.IO.File.WriteAllBytes(path, tex.EncodeToJPG(90));
            rt.Release();
            return path;
        }

        [SaturaHandle("Stops filming, returns the frame count")]
        public static int RecStop() => FrameRecorder.End();

        [SaturaHandle("Sets how long the bot waits before aiming")]
        public static string BotDelay(float s) { G.botDelay = s; return State(); }

        [SaturaHandle("Game state summary")]
        public static string State()
        {
            var g = G;
            return $"state={g.state} stage={g.stage} shot={g.shotIndex} wrecked={g.wrecked}/{g.total} pct={g.Percent:0.0} stars={g.Stars} coins={g.coins} awake={g.BlocksAwake()} last='{g.lastResult}' fps={1f / Mathf.Max(0.0001f, Time.smoothDeltaTime):0} ts={Time.timeScale}";
        }
    }
}
#endif
