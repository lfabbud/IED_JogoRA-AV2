using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Toca efeitos sonoros. Um objeto "Audio" com este script em cada cena.
public class Sfx : MonoBehaviour
{
    static Sfx instance;
    // Master Geral (GameSettings.soundVolumes.masterGeral): multiplica todos os efeitos; cada cena o define ao começar.
    public static float Volume = 1f;
    AudioSource source;
    AudioSource loopSource;
    AudioSource stepsSource;
    Coroutine timed;

    void Awake()
    {
        instance = this;
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        loopSource = gameObject.AddComponent<AudioSource>();
        loopSource.playOnAwake = false;
        loopSource.spatialBlend = 0f;
        loopSource.loop = true;
        // Passadas da Lu: tocador próprio em repetição, separado do som da tontura (loopSource).
        stepsSource = gameObject.AddComponent<AudioSource>();
        stepsSource.playOnAwake = false;
        stepsSource.spatialBlend = 0f;
        stepsSource.loop = true;
    }

    static AudioClip buttonClip;
    static float buttonVolume = 1f;

    // Liga o som de botão em todos os Button da cena (inclusive os desativados), menos os filhos de "exclude".
    // "skip": botões que têm som próprio (ver HookSpecific) e não recebem o som de botão comum.
    public static void HookButtons(AudioClip clip, Transform exclude = null, float volume = 1f, Button[] skip = null)
    {
        buttonClip = clip;
        buttonVolume = volume;
        if (clip == null) return;
        foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (exclude != null && b.transform.IsChildOf(exclude)) continue;
            if (skip != null && System.Array.IndexOf(skip, b) >= 0) continue;
            b.onClick.AddListener(PlayButton);
        }
    }

    // Som próprio de um botão. Vazio: o botão toca o som de botão comum. O som termina inteiro mesmo que o botão troque de cena.
    public static void HookSpecific(Button b, AudioClip clip, float volume = 1f)
    {
        if (b == null) return;
        if (clip == null) b.onClick.AddListener(PlayButton);
        else b.onClick.AddListener(() => PlayPersistent(clip, volume));
    }

    // Toca o som num objeto que sobrevive à troca de cena (usado pelos botões que mudam de cena).
    public static void PlayPersistent(AudioClip clip, float volume = 1f)
    {
        if (clip == null) return;
        var go = new GameObject("SfxPersistente");
        Object.DontDestroyOnLoad(go);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.PlayOneShot(clip, volume * Volume);
        Object.Destroy(go, clip.length + 0.5f);
    }

    public static void PlayButton()
    {
        Play(buttonClip, buttonVolume);
    }

    public static void Play(AudioClip clip, float volume = 1f)
    {
        if (instance == null || instance.source == null || clip == null) return;
        instance.source.PlayOneShot(clip, volume * Volume);
    }

    // Toca o clipe em repetição por exatamente "seconds" segundos (usado no som da tontura).
    public static void PlayFor(AudioClip clip, float seconds, float volume = 1f)
    {
        if (instance == null || clip == null) return;
        instance.StopTimedInternal();
        instance.timed = instance.StartCoroutine(instance.TimedRoutine(clip, seconds, volume));
    }

    // Passadas: toca o clipe em repetição, desde o começo, até StopSteps.
    public static void StartSteps(AudioClip clip, float volume = 1f)
    {
        if (instance == null || instance.stepsSource == null || clip == null) return;
        var src = instance.stepsSource;
        src.Stop();
        src.clip = clip;
        src.volume = volume * Volume;
        src.Play();
    }

    public static void StopSteps()
    {
        if (instance != null && instance.stepsSource != null) instance.stepsSource.Stop();
    }

    public static void StopTimed()
    {
        if (instance != null) instance.StopTimedInternal();
    }

    void StopTimedInternal()
    {
        if (timed != null) StopCoroutine(timed);
        timed = null;
        if (loopSource != null) loopSource.Stop();
    }

    IEnumerator TimedRoutine(AudioClip clip, float seconds, float volume)
    {
        loopSource.clip = clip;
        loopSource.volume = volume * Volume;
        loopSource.Play();
        yield return new WaitForSeconds(seconds);
        loopSource.Stop();
        timed = null;
    }
}
