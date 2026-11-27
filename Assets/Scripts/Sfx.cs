using UnityEngine;

namespace Rubble
{
    /// Every sound effect is synthesised at start: no audio files except the music track.
    public class Sfx : MonoBehaviour
    {
        const int Rate = 44100;
        AudioClip stretch, launch, thud, clack, splash, boom, coin, star, clear, fail, start, gold, tick;
        AudioSource[] pool;
        AudioSource musicSrc;
        int next;
        float lastClack, lastSplash, lastCoin;

        public void Init(AudioClip music)
        {
            stretch = Make("stretch", 0.35f, Stretch);
            launch = Make("launch", 0.45f, Launch);
            thud = Make("thud", 0.6f, ThudWave);
            clack = Make("clack", 0.09f, Clack);
            splash = Make("splash", 0.55f, Splash);
            boom = Make("boom", 1.4f, Boom);
            coin = Make("coin", 0.25f, Coin);
            gold = Make("gold", 0.5f, Gold);
            star = Make("star", 0.6f, Star);
            clear = Make("clear", 1.3f, Clear);
            fail = Make("fail", 0.9f, Fail);
            start = Make("start", 0.5f, StartJ);
            tick = Make("tick", 0.03f, t => (Hash(t) - 0.5f) * Env(t, 0.001f, 0.008f) * 0.6f);
            pool = new AudioSource[16];
            for (int i = 0; i < pool.Length; i++) { pool[i] = gameObject.AddComponent<AudioSource>(); pool[i].playOnAwake = false; }
            musicSrc = gameObject.AddComponent<AudioSource>();
            musicSrc.clip = music; musicSrc.loop = true; musicSrc.volume = 0.42f; musicSrc.playOnAwake = false;
        }

        public void Music(bool on)
        {
            if (musicSrc == null || musicSrc.clip == null) return;
            if (on && !musicSrc.isPlaying) musicSrc.Play(); else if (!on) musicSrc.Stop();
        }

        void Play(AudioClip c, float vol, float pitch)
        {
            var s = pool[next]; next = (next + 1) % pool.Length;
            s.clip = c; s.volume = vol; s.pitch = pitch; s.Play();
        }

        public void Stretch() => Play(stretch, 0.35f, Random.Range(0.95f, 1.05f));
        public void Launch() => Play(launch, 0.7f, Random.Range(0.95f, 1.05f));
        public void Thud(float k) => Play(thud, Mathf.Clamp(0.35f + k * 0.5f, 0.3f, 0.95f), Random.Range(0.9f, 1.1f));
        public void Clack(int n)
        {
            if (Game.clock - lastClack < 0.035f) return;
            lastClack = Game.clock;
            Play(clack, Mathf.Clamp(0.25f + n * 0.04f, 0.25f, 0.7f), Random.Range(0.8f, 1.35f));
        }
        public void Splash()
        {
            if (Game.clock - lastSplash < 0.08f) return;
            lastSplash = Game.clock;
            Play(splash, 0.5f, Random.Range(0.85f, 1.2f));
        }
        public void Boom() => Play(boom, 1f, 1f);
        public void Coin(int n)
        {
            if (Game.clock - lastCoin < 0.06f) return;
            lastCoin = Game.clock;
            Play(coin, 0.3f, 1f + Mathf.Min(n, 12) * 0.04f);
        }
        public void Gold() => Play(gold, 0.55f, 1f);
        public void Star(int i) => Play(star, 0.6f, 1f + i * 0.19f);
        public void Clear() => Play(clear, 0.7f, 1f);
        public void Fail() => Play(fail, 0.6f, 1f);
        public void StartJingle() => Play(start, 0.6f, 1f);
        public void Tick() => Play(tick, 0.25f, Random.Range(0.9f, 1.2f));

        delegate float Wave(float t);
        static AudioClip Make(string name, float seconds, Wave w)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(w(i / (float)Rate), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        static float Env(float t, float a, float r) => t < a ? t / a : Mathf.Exp(-(t - a) / r * 3f);
        static float Sq(float ph) => Mathf.Sin(ph) > 0 ? 1f : -1f;
        static float Tri(float ph) { float x = ph / (2 * Mathf.PI); x -= Mathf.Floor(x); return 4f * Mathf.Abs(x - 0.5f) - 1f; }
        static float Hash(float t) { float x = Mathf.Sin(t * 12345.678f) * 43758.5453f; return x - Mathf.Floor(x); }

        // low-passed noise, a crude one-pole filter with static state per call sequence
        static float lp;
        static float LpNoise(float t, float k) { lp += ((Hash(t) - 0.5f) * 2f - lp) * k; return lp; }

        static float Stretch(float t)
        {
            // rubber band creak: rising, slightly buzzy
            float f = 180f + 520f * t;
            float ph = 2 * Mathf.PI * (180f * t + 260f * t * t);
            return (Tri(ph) * 0.5f + Sq(ph * 0.5f) * 0.12f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.35f)) * 0.35f * (0.8f + 0.2f * Mathf.Sin(2 * Mathf.PI * 30 * t)) + f * 0f;
        }

        static float Launch(float t)
        {
            // twang + whoosh
            float tw = Mathf.Sin(2 * Mathf.PI * (330f * t - 120f * t * t)) * Env(t, 0.002f, 0.12f) * 0.45f;
            float wh = LpNoise(t, 0.18f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.45f)) * 0.9f;
            return tw + wh;
        }

        static float ThudWave(float t)
        {
            float f = 95f * (1f + 1.2f * Mathf.Exp(-t * 25f));
            float body = Mathf.Sin(2 * Mathf.PI * f * t) * Env(t, 0.002f, 0.18f) * 0.9f;
            float crunch = (Hash(t * 3f) - 0.5f) * Env(t, 0.001f, 0.08f) * 0.9f;
            return body + crunch;
        }

        static float Clack(float t)
        {
            // hollow wooden toy block knock
            float s = Mathf.Sin(2 * Mathf.PI * 1250f * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 2010f * t) * 0.3f + Mathf.Sin(2 * Mathf.PI * 690f * t) * 0.3f;
            return (s * Env(t, 0.0008f, 0.02f) + (Hash(t) - 0.5f) * Env(t, 0.0005f, 0.004f)) * 0.7f;
        }

        static float Splash(float t)
        {
            float n = LpNoise(t, 0.35f + 0.3f * Mathf.Exp(-t * 6f));
            float bloop = Mathf.Sin(2 * Mathf.PI * (500f * t + 900f * t * t)) * Env(t, 0.004f, 0.06f) * 0.25f;
            return n * Env(t, 0.006f, 0.22f) * 1.3f + bloop;
        }

        static float Boom(float t)
        {
            float f = 60f * (1f + 2f * Mathf.Exp(-t * 12f));
            float body = Mathf.Sin(2 * Mathf.PI * f * t) * Env(t, 0.003f, 0.45f) * 0.9f;
            float n = LpNoise(t, 0.12f + 0.5f * Mathf.Exp(-t * 8f)) * Env(t, 0.002f, 0.6f) * 1.6f;
            return body + n;
        }

        static float Coin(float t)
        {
            float s = Sq(2 * Mathf.PI * 1568f * t) * Env(t, 0.001f, 0.05f) * 0.12f;
            if (t > 0.05f) { float u = t - 0.05f; s += Sq(2 * Mathf.PI * 2093f * u) * Env(u, 0.001f, 0.08f) * 0.12f; }
            return s;
        }

        static float Gold(float t)
        {
            float[] n = { 1046.5f, 1318.5f, 1568f, 2093f };
            float s = 0;
            for (int i = 0; i < 4; i++) { float st = i * 0.045f; if (t < st) continue; float u = t - st; s += Mathf.Sin(2 * Mathf.PI * n[i] * u) * Env(u, 0.002f, 0.15f) * 0.28f; }
            return s;
        }

        static float Star(float t)
        {
            float ph = 2 * Mathf.PI * 880f * t;
            return (Mathf.Sin(ph) * 0.5f + Mathf.Sin(ph * 2f) * 0.2f + Mathf.Sin(ph * 3f) * 0.08f) * Env(t, 0.003f, 0.25f) * 0.6f;
        }

        static float Clear(float t)
        {
            float[] n = { 523.25f, 659.25f, 783.99f, 1046.5f, 783.99f, 1046.5f };
            float[] st = { 0f, 0.1f, 0.2f, 0.3f, 0.5f, 0.6f };
            float s = 0;
            for (int i = 0; i < n.Length; i++)
            {
                if (t < st[i]) continue; float u = t - st[i];
                float ph = 2 * Mathf.PI * n[i] * u;
                s += (Tri(ph) * 0.35f + Sq(ph) * 0.06f) * Env(u, 0.004f, i == n.Length - 1 ? 0.5f : 0.12f);
            }
            return s * 0.6f;
        }

        static float Fail(float t)
        {
            float[] n = { 392f, 349.2f, 311.1f, 233.1f };
            float s = 0;
            for (int i = 0; i < 4; i++) { float st = i * 0.15f; if (t < st) continue; float u = t - st; s += Tri(2 * Mathf.PI * n[i] * u) * Env(u, 0.004f, i == 3 ? 0.4f : 0.12f) * 0.35f; }
            return s;
        }

        static float StartJ(float t)
        {
            float[] n = { 392f, 587.3f, 784f };
            float s = 0;
            for (int i = 0; i < 3; i++) { float st = i * 0.1f; if (t < st) continue; float u = t - st; s += Tri(2 * Mathf.PI * n[i] * u) * Env(u, 0.004f, 0.2f) * 0.35f; }
            return s;
        }
    }
}
