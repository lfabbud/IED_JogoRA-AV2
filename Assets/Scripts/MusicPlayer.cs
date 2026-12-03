using System.Collections.Generic;
using UnityEngine;

// Trilha sonora com fade in e fade out. Fica viva entre as cenas: ao entrar numa cena, a trilha anterior some
// em "fadeOut" segundos e a nova entra em "fadeIn" segundos. Se a cena pedir a mesma trilha, ela continua sem cortar.
// Pause: a trilha some em "fadeOut" segundos e fica parada no ponto em que estava. Se a cena seguinte pedir a mesma trilha
// (Play), ela volta desse ponto; se pedir outra, a trilha parada é descartada.
// Duck: abaixa o volume da trilha para uma fração do volume normal (pause do jogo, busca de pôsteres) sem parar a música; Duck(1) devolve o volume normal.
// A trilha não é afetada pela pausa de áudio do jogo (AudioListener.pause): só o Duck muda o volume dela.
public class MusicPlayer : MonoBehaviour
{
    class Voice
    {
        public AudioSource src;
        public float target;
        public float rate;
        public bool paused;
        public float baseVolume;
    }

    static MusicPlayer inst;
    readonly List<Voice> voices = new List<Voice>();
    Voice current;
    float duckFactor = 1f;

    static void Ensure()
    {
        if (inst != null) return;
        var go = new GameObject("MusicPlayer");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<MusicPlayer>();
    }

    public static void Play(AudioClip clip, float volume, float fadeIn, float fadeOut)
    {
        Ensure();
        inst.Switch(clip, volume, fadeIn, fadeOut);
    }

    // Some em "fadeOut" segundos e fica parada no ponto em que estava (sem trilha tocando até o próximo Play).
    public static void Pause(float fadeOut)
    {
        if (inst == null || inst.current == null) return;
        inst.current.paused = true;
        SetTarget(inst.current, 0f, fadeOut);
    }

    // Abaixa a trilha atual para "factor" vezes o volume normal (0 a 1), em "seconds" segundos. Duck(1, s) devolve o volume normal.
    public static void Duck(float factor, float seconds)
    {
        if (inst == null) return;
        inst.duckFactor = Mathf.Clamp01(factor);
        var c = inst.current;
        if (c == null || c.paused) return;
        SetTarget(c, c.baseVolume * inst.duckFactor, seconds);
    }

    void Switch(AudioClip clip, float volume, float fadeIn, float fadeOut)
    {
        duckFactor = 1f;
        if (current != null && clip != null && current.src.clip == clip)
        {
            current.baseVolume = volume;
            if (current.paused)
            {
                current.paused = false;
                current.src.UnPause();
            }
            SetTarget(current, volume, fadeIn);
            return;
        }
        if (current != null)
        {
            current.paused = false;
            SetTarget(current, 0f, fadeOut);
            current = null;
        }
        if (clip == null) return;

        var v = new Voice();
        v.src = gameObject.AddComponent<AudioSource>();
        v.src.clip = clip;
        v.src.loop = true;
        v.src.spatialBlend = 0f;
        v.src.ignoreListenerPause = true;
        v.src.volume = 0f;
        v.baseVolume = volume;
        v.src.Play();
        SetTarget(v, volume, fadeIn);
        voices.Add(v);
        current = v;
    }

    static void SetTarget(Voice v, float target, float seconds)
    {
        v.target = Mathf.Clamp01(target);
        v.rate = Mathf.Max(0.0001f, Mathf.Abs(v.target - v.src.volume)) / Mathf.Max(0.01f, seconds);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        for (int i = voices.Count - 1; i >= 0; i--)
        {
            var v = voices[i];
            v.src.volume = Mathf.MoveTowards(v.src.volume, v.target, v.rate * dt);
            if (v.paused)
            {
                if (v.src.volume <= 0f && v.src.isPlaying) v.src.Pause();
                continue;
            }
            if (v.target <= 0f && v.src.volume <= 0f)
            {
                Destroy(v.src);
                voices.RemoveAt(i);
            }
        }
    }
}
