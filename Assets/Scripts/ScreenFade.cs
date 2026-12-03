using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Fade das telas da interface, em todas as cenas. As durações vêm de Game Settings > Fades (cada cena as copia ao iniciar, por Configure).
// Com 0, a troca acontece sem fade.
// Usa o tempo real (não o Time Scale): o fade também funciona com o jogo pausado.
// Este componente é criado sozinho, em Play, num objeto "ScreenFade" que atravessa as cenas.
// LoadScene: troca de cena com fade. A interface da cena atual some em fade para transparente (mesma duração) e só então a cena nova é carregada;
// a cena nova abre com a primeira tela entrando em fade.
// LoadSceneBlack / FadeFromBlack: fade para o preto e saída do preto, com uma tela preta própria que atravessa as cenas.
public class ScreenFade : MonoBehaviour
{
    // Durações em segundos (Game Settings > Fades).
    public static float SceneOut = 1f;
    public static float SceneIn = 1f;
    public static float ScreenOut = 0.3f;
    public static float ScreenIn = 0.3f;
    public static float BlackOut = 1.2f;
    public static float BlackIn = 1.2f;
    public static float AppStartIn = 1.5f;
    public static float ButtonSeconds = 0.3f;

    // Tempo de um quadro, limitado: um travamento (por exemplo, ao abrir uma cena pesada) desconta só um pedaço do fade, não ele inteiro.
    const float MaxFrameSeconds = 0.05f;
    static float FrameTime { get { return Mathf.Min(Time.unscaledDeltaTime, MaxFrameSeconds); } }

    public static void Configure(GameSettings s)
    {
        if (s == null) return;
        SceneOut = s.sceneFadeOutSeconds;
        SceneIn = s.sceneFadeInSeconds;
        ScreenOut = s.screenFadeOutSeconds;
        ScreenIn = s.screenFadeInSeconds;
        BlackOut = s.blackFadeOutSeconds;
        BlackIn = s.blackFadeInSeconds;
        AppStartIn = s.appStartFadeSeconds;
        ButtonSeconds = s.buttonFadeSeconds;
    }

    class Base
    {
        public float alpha = 1f;
        public bool interactable = true;
        public bool blocks = true;
    }

    class Running
    {
        public Coroutine routine;
        public List<CanvasGroup> set;
        public bool childrenMode;
        public bool fadeIn;
        public float dur;
        public float delay;
        public Graphic hiddenBackground;
    }

    static readonly Dictionary<CanvasGroup, Base> bases = new Dictionary<CanvasGroup, Base>();
    static readonly Dictionary<GameObject, Running> running = new Dictionary<GameObject, Running>();
    static ScreenFade inst;
    static bool loading;

    static Image overlay;
    static Coroutine overlayRoutine;

    // Verdadeiro entre o fim do fade para o preto e o início da saída do preto na cena nova.
    public static bool BlackPending { get; private set; }

    // Nome da primeira cena carregada ao iniciar o Play/app.
    public static string FirstScene { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        bases.Clear();
        running.Clear();
        inst = null;
        loading = false;
        overlay = null;
        overlayRoutine = null;
        BlackPending = false;
        FirstScene = null;
        SceneOut = 1f;
        SceneIn = 1f;
        ScreenOut = 0.3f;
        ScreenIn = 0.3f;
        BlackOut = 1.2f;
        BlackIn = 1.2f;
        AppStartIn = 1.5f;
        ButtonSeconds = 0.3f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void RememberFirstScene()
    {
        FirstScene = SceneManager.GetActiveScene().name;
    }

    static ScreenFade Instance
    {
        get
        {
            if (inst == null)
            {
                var go = new GameObject("ScreenFade");
                DontDestroyOnLoad(go);
                inst = go.AddComponent<ScreenFade>();
            }
            return inst;
        }
    }

    // ---------- uso pelos outros scripts ----------

    // Troca de cena com fade. Toques que pedem outra troca durante o fade são ignorados.
    public static void LoadScene(string sceneName)
    {
        if (loading) return;
        if (!Application.isPlaying || SceneOut <= 0f || !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            SceneManager.LoadScene(sceneName);
            return;
        }
        loading = true;
        Instance.StartCoroutine(LoadRoutine(sceneName));
    }

    static IEnumerator LoadRoutine(string sceneName)
    {
        var groups = new List<CanvasGroup>();
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (c == null || !c.isRootCanvas) continue;
            if (overlay != null && c.gameObject == overlay.gameObject) continue;
            // Canvas que atravessam as cenas (tela da webcam do Editor, tela preta) não fazem parte da interface da cena.
            if (c.gameObject.scene.name == "DontDestroyOnLoad") continue;
            groups.Add(Touch(c.gameObject));
        }
        Block(groups, true);

        float t = 0f;
        float dur = Mathf.Max(0.01f, SceneOut);
        while (t < dur)
        {
            t += FrameTime;
            float k = Mathf.Clamp01(t / dur);
            k = k * k * (3f - 2f * k);
            Apply(groups, 1f - k);
            yield return null;
        }
        loading = false;
        SceneManager.LoadScene(sceneName);
    }

    // Troca de cena escurecendo até o preto (duração: Seconds). A cena nova deve chamar FadeFromBlack ao iniciar.
    public static void LoadSceneBlack(string sceneName)
    {
        if (loading) return;
        if (!Application.isPlaying || !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            SceneManager.LoadScene(sceneName);
            return;
        }
        loading = true;
        Instance.StartCoroutine(LoadBlackRoutine(sceneName));
    }

    static IEnumerator LoadBlackRoutine(string sceneName)
    {
        var img = Overlay;
        img.raycastTarget = true;
        float dur = BlackOut;
        if (dur > 0f)
        {
            float t = 0f;
            while (t < dur)
            {
                t += FrameTime;
                float k = Mathf.Clamp01(t / dur);
                k = k * k * (3f - 2f * k);
                SetOverlayAlpha(k);
                yield return null;
            }
        }
        SetOverlayAlpha(1f);
        BlackPending = true;
        loading = false;
        SceneManager.LoadScene(sceneName);
    }

    // Começa a cena no preto e sai do preto em "seconds" segundos.
    public static void FadeFromBlack(float seconds)
    {
        if (!Application.isPlaying) return;
        BlackPending = false;
        var img = Overlay;
        img.raycastTarget = false;
        if (overlayRoutine != null) Instance.StopCoroutine(overlayRoutine);
        if (seconds <= 0f)
        {
            SetOverlayAlpha(0f);
            return;
        }
        SetOverlayAlpha(1f);
        overlayRoutine = Instance.StartCoroutine(FromBlackRoutine(seconds));
    }

    static IEnumerator FromBlackRoutine(float seconds)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += FrameTime;
            float k = Mathf.Clamp01(t / seconds);
            k = k * k * (3f - 2f * k);
            SetOverlayAlpha(1f - k);
            yield return null;
        }
        SetOverlayAlpha(0f);
        overlayRoutine = null;
    }

    static void SetOverlayAlpha(float a)
    {
        var img = Overlay;
        img.color = new Color(0f, 0f, 0f, a);
    }

    // Tela preta por cima de tudo, criada uma vez e mantida entre as cenas.
    static Image Overlay
    {
        get
        {
            if (overlay == null)
            {
                var go = new GameObject("TelaPreta", typeof(RectTransform));
                go.transform.SetParent(Instance.transform, false);
                var cv = go.AddComponent<Canvas>();
                cv.renderMode = RenderMode.ScreenSpaceOverlay;
                cv.sortingOrder = 32000;
                go.AddComponent<GraphicRaycaster>();
                overlay = go.AddComponent<Image>();
                overlay.color = new Color(0f, 0f, 0f, 0f);
                overlay.raycastTarget = false;
            }
            return overlay;
        }
    }

    // Liga ou desliga um objeto com fade (por exemplo a pausa e o aviso de fase desbloqueada).
    public static void SetActive(GameObject go, bool active)
    {
        Fade(go, active, ScreenIn, ScreenOut);
    }

    // Liga ou desliga um botão com fade, com a duração de Game Settings > Button Fade Seconds (a mesma para entrar e para sair).
    public static void ShowButton(GameObject go, bool show)
    {
        Fade(go, show, ButtonSeconds, ButtonSeconds);
    }

    static void Fade(GameObject go, bool active, float secondsIn, float secondsOut)
    {
        if (go == null) return;
        float d = active ? secondsIn : secondsOut;
        if (!Application.isPlaying || d <= 0f)
        {
            SetActiveNow(go, active);
            return;
        }
        bool fadingOut = IsFadingOut(go);
        if (active)
        {
            if (go.activeSelf && !fadingOut) return;
            Begin(go, true, false, null, d, 0f);
        }
        else
        {
            if (!go.activeSelf || fadingOut) return;
            Begin(go, false, false, null, d, 0f);
        }
    }

    // Primeira tela de uma cena: entra em fade com a duração de troca de cena (Scene Fade In Seconds).
    public static void ShowFirstScreen(GameObject go)
    {
        if (go == null) return;
        if (!Application.isPlaying || SceneIn <= 0f)
        {
            SetActiveNow(go, true);
            return;
        }
        Begin(go, true, false, null, SceneIn, 0f);
    }

    // Liga ou desliga na hora, cancelando qualquer fade em andamento nesse objeto.
    public static void SetActiveNow(GameObject go, bool active)
    {
        if (go == null) return;
        if (Application.isPlaying) Cancel(go);
        go.SetActive(active);
    }

    // Troca de tela dentro da cena: primeiro a tela que sai some por inteiro (Screen Fade Out Seconds), depois a nova entra (Screen Fade In Seconds).
    // Se a tela que sai e a nova têm o mesmo fundo (mesmo sprite e mesma cor na imagem da própria tela),
    // o fundo fica parado e só o conteúdo (os filhos da tela) faz fade.
    public static void Transition(List<GameObject> outgoing, GameObject target)
    {
        Prune();
        bool needIn = target != null && (!target.activeSelf || IsFadingOut(target));

        var leaving = new List<GameObject>();
        foreach (var o in outgoing)
        {
            if (o != null && o.activeSelf && !IsFadingOut(o)) leaving.Add(o);
        }

        bool animOut = ScreenOut > 0f && Application.isPlaying;
        bool same = needIn && animOut && leaving.Count == 1 && SameBackground(leaving[0], target);

        foreach (var o in leaving)
        {
            if (animOut) Begin(o, false, same, same ? o.GetComponent<Graphic>() : null, ScreenOut, 0f);
            else SetActiveNow(o, false);
        }
        if (needIn)
        {
            if (ScreenIn > 0f && Application.isPlaying)
                Begin(target, true, same, null, ScreenIn, leaving.Count > 0 && animOut ? ScreenOut : 0f);
            else SetActiveNow(target, true);
        }
    }

    // ---------- interno ----------

    static bool IsFadingOut(GameObject go)
    {
        Running r;
        return running.TryGetValue(go, out r) && !r.fadeIn;
    }

    static bool SameBackground(GameObject a, GameObject b)
    {
        var ga = a.GetComponent<Graphic>();
        var gb = b.GetComponent<Graphic>();
        if (ga == null || gb == null || !ga.enabled || !gb.enabled) return false;
        var ia = ga as Image;
        var ib = gb as Image;
        Sprite sa = ia != null ? ia.sprite : null;
        Sprite sb = ib != null ? ib.sprite : null;
        return sa == sb && ga.color == gb.color;
    }

    static void Begin(GameObject go, bool fadeIn, bool childrenMode, Graphic hideBackground, float dur, float delay)
    {
        Cancel(go);

        var set = new List<CanvasGroup>();
        if (!childrenMode) set.Add(Touch(go));
        else
        {
            foreach (Transform c in go.transform) set.Add(Touch(c.gameObject));
        }

        var r = new Running();
        r.set = set;
        r.childrenMode = childrenMode;
        r.fadeIn = fadeIn;
        r.dur = dur;
        r.delay = delay;
        r.hiddenBackground = hideBackground;

        if (fadeIn)
        {
            go.SetActive(true);
            Apply(set, 0f);
            if (delay > 0f) Block(set, true);
        }
        else
        {
            Block(set, true);
            if (hideBackground != null) hideBackground.enabled = false;
        }

        running[go] = r;
        r.routine = Instance.StartCoroutine(Run(go, r));
    }

    static void Cancel(GameObject go)
    {
        Running r;
        if (!running.TryGetValue(go, out r)) return;
        if (r.routine != null && inst != null) inst.StopCoroutine(r.routine);
        Finish(go, r);
    }

    static IEnumerator Run(GameObject go, Running r)
    {
        float wait = 0f;
        while (wait < r.delay)
        {
            if (go == null) yield break;
            wait += FrameTime;
            yield return null;
        }
        float t = 0f;
        float dur = Mathf.Max(0.01f, r.dur);
        while (t < dur)
        {
            if (go == null) yield break;
            t += FrameTime;
            float k = Mathf.Clamp01(t / dur);
            k = k * k * (3f - 2f * k);
            Apply(r.set, r.fadeIn ? k : 1f - k);
            yield return null;
        }
        Finish(go, r);
    }

    // Estado final: tudo volta aos valores originais; quem saiu fica desativado.
    static void Finish(GameObject go, Running r)
    {
        running.Remove(go);
        if (r.hiddenBackground != null) r.hiddenBackground.enabled = true;
        if (go == null) return;
        Apply(r.set, 1f);
        Block(r.set, false);
        if (!r.fadeIn) go.SetActive(false);
    }

    static CanvasGroup Touch(GameObject g)
    {
        var cg = g.GetComponent<CanvasGroup>();
        if (cg == null)
        {
            cg = g.AddComponent<CanvasGroup>();
            bases[cg] = new Base();
        }
        else if (!bases.ContainsKey(cg))
        {
            bases[cg] = new Base { alpha = cg.alpha, interactable = cg.interactable, blocks = cg.blocksRaycasts };
        }
        return cg;
    }

    static void Apply(List<CanvasGroup> set, float factor)
    {
        foreach (var cg in set)
        {
            if (cg == null) continue;
            Base b;
            float a = bases.TryGetValue(cg, out b) ? b.alpha : 1f;
            cg.alpha = a * factor;
        }
    }

    static void Block(List<CanvasGroup> set, bool blocked)
    {
        foreach (var cg in set)
        {
            if (cg == null) continue;
            Base b;
            if (!bases.TryGetValue(cg, out b)) b = new Base();
            cg.interactable = !blocked && b.interactable;
            cg.blocksRaycasts = !blocked && b.blocks;
        }
    }

    // Tira do registro os componentes e objetos que já foram destruídos (troca de cena).
    static void Prune()
    {
        List<CanvasGroup> deadGroups = null;
        foreach (var kv in bases)
        {
            if (kv.Key == null)
            {
                if (deadGroups == null) deadGroups = new List<CanvasGroup>();
                deadGroups.Add(kv.Key);
            }
        }
        if (deadGroups != null) foreach (var g in deadGroups) bases.Remove(g);

        List<GameObject> deadObjects = null;
        foreach (var kv in running)
        {
            if (kv.Key == null)
            {
                if (deadObjects == null) deadObjects = new List<GameObject>();
                deadObjects.Add(kv.Key);
            }
        }
        if (deadObjects != null) foreach (var o in deadObjects) running.Remove(o);
    }
}
