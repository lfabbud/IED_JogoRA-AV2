#if UNITY_EDITOR
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

// Só no Editor (nunca vai para o build): em Play, mostra a webcam do computador no lugar da câmera do AR, que no Mac não existe.
// Entra sozinho em toda cena que tiver um AR Camera Background ligado (SCN_2.Scanner e, depois da seção "Colocar em RA", SCN_3.Jogo).
// Na cena do jogo, enquanto ela ainda tiver a Main Camera comum (sem AR Camera Background), a webcam aparece atrás dessa câmera.
// Não há nada a montar nem a adicionar na cena.
// A imagem é um quadro 3D desenhado ao fundo, antes de tudo: a interface e os objetos 3D aparecem na frente dela.
// Se uma sessão de AR de verdade estiver rodando (por exemplo, com XR Simulation), a webcam não aparece.
// Nas cenas com câmera aparece a caixa "Câmera", no canto superior direito: desmarcada, a webcam é desligada (para testar o jogo sem a câmera).
public class EditorWebcamPreview : MonoBehaviour
{
    static EditorWebcamPreview instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("EditorWebcamPreview");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<EditorWebcamPreview>();
    }

    WebCamTexture webcam;
    GameObject quad;
    Renderer quadRenderer;
    Material quadMat;
    Camera arCamera;
    bool active;
    bool warned;
    float nextCheck;
    bool userOn = true;
    GameObject toggleRoot;
    Image toggleMark;

    void Update()
    {
        if (Time.unscaledTime >= nextCheck)
        {
            nextCheck = Time.unscaledTime + 0.5f;
            Evaluate();
        }
        if (active) Fit();
    }

    void OnDestroy()
    {
        if (webcam != null && webcam.isPlaying) webcam.Stop();
        if (instance == this) instance = null;
    }

    static bool ArSessionRunning()
    {
        var st = ARSession.state;
        return st == ARSessionState.Ready || st == ARSessionState.SessionInitializing || st == ARSessionState.SessionTracking;
    }

    void Evaluate()
    {
        Camera cam = null;
        var bg = FindFirstObjectByType<ARCameraBackground>();
        if (bg != null && bg.isActiveAndEnabled) cam = bg.GetComponent<Camera>();
        else if (SceneManager.GetActiveScene().name == Nav.GameScene) cam = Camera.main;

        bool available = cam != null && !ArSessionRunning();
        SetToggleVisible(available);
        bool want = available && userOn;
        if (!want)
        {
            if (active) Hide();
            return;
        }
        if (!active || cam != arCamera) Show(cam);
    }

    void SetToggleVisible(bool visible)
    {
        if (visible && toggleRoot == null) BuildToggle();
        if (toggleRoot != null && toggleRoot.activeSelf != visible) toggleRoot.SetActive(visible);
    }

    void BuildToggle()
    {
        toggleRoot = new GameObject("CaixaCamera");
        toggleRoot.transform.SetParent(transform, false);
        var cv = toggleRoot.AddComponent<Canvas>();
        cv.renderMode = RenderMode.ScreenSpaceOverlay;
        cv.sortingOrder = 5000;
        var scaler = toggleRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        toggleRoot.AddComponent<GraphicRaycaster>();

        var row = new GameObject("Linha", typeof(RectTransform), typeof(Image), typeof(Button));
        row.transform.SetParent(toggleRoot.transform, false);
        var rect = (RectTransform)row.transform;
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-20f, -20f);
        rect.sizeDelta = new Vector2(300f, 80f);
        var bg = row.GetComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.6f);
        var btn = row.GetComponent<Button>();
        btn.targetGraphic = bg;
        btn.onClick.AddListener(ToggleCamera);

        var box = new GameObject("Caixa", typeof(RectTransform), typeof(Image));
        box.transform.SetParent(row.transform, false);
        var br = (RectTransform)box.transform;
        br.anchorMin = new Vector2(0f, 0.5f);
        br.anchorMax = new Vector2(0f, 0.5f);
        br.pivot = new Vector2(0f, 0.5f);
        br.anchoredPosition = new Vector2(16f, 0f);
        br.sizeDelta = new Vector2(48f, 48f);
        box.GetComponent<Image>().color = Color.white;

        var m = new GameObject("Marca", typeof(RectTransform), typeof(Image));
        m.transform.SetParent(box.transform, false);
        var mr = (RectTransform)m.transform;
        mr.anchorMin = Vector2.zero;
        mr.anchorMax = Vector2.one;
        mr.offsetMin = new Vector2(8f, 8f);
        mr.offsetMax = new Vector2(-8f, -8f);
        toggleMark = m.GetComponent<Image>();
        toggleMark.color = new Color(0.1f, 0.6f, 0.2f, 1f);
        toggleMark.enabled = userOn;
        toggleMark.raycastTarget = false;

        var tgo = new GameObject("Texto", typeof(RectTransform));
        tgo.transform.SetParent(row.transform, false);
        var t = tgo.AddComponent<TextMeshProUGUI>();
        if (LevelThemeApplier.ButtonFont != null) t.font = LevelThemeApplier.ButtonFont;
        t.text = "Câmera";
        t.fontSize = 10f;
        t.alignment = TextAlignmentOptions.Left;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.color = Color.white;
        t.raycastTarget = false;
        var tr = (RectTransform)tgo.transform;
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(80f, 0f);
        tr.offsetMax = new Vector2(-10f, 0f);
    }

    void ToggleCamera()
    {
        userOn = !userOn;
        if (toggleMark != null) toggleMark.enabled = userOn;
        Evaluate();
    }

    void Show(Camera cam)
    {
        if (cam == null) return;
        arCamera = cam;

        if (quad == null)
        {
            // Quadro 3D (não um Canvas) desenhado antes de tudo (fila Background), sem escrever profundidade:
            // o plano de oclusão da esteira e os objetos do jogo ficam sempre na frente dele.
            quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Fundo";
            var col = quad.GetComponent<Collider>();
            if (col != null) Destroy(col);
            quad.transform.SetParent(transform, false);
            quadRenderer = quad.GetComponent<Renderer>();
            quadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            quadRenderer.receiveShadows = false;
            var sh = Shader.Find("Unlit/Texture");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh != null)
            {
                quadMat = new Material(sh);
                quadMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Background;
                if (quadMat.HasProperty("_ZWrite")) quadMat.SetInt("_ZWrite", 0);
                quadRenderer.sharedMaterial = quadMat;
            }
        }
        quad.layer = 0;
        quad.SetActive(true);
        PlaceQuad();

        if (webcam == null)
        {
            if (WebCamTexture.devices.Length == 0)
            {
                if (!warned)
                {
                    warned = true;
                    Debug.LogWarning("EditorWebcamPreview: nenhuma webcam encontrada (ou a Unity ainda não tem permissão de câmera no macOS).");
                }
                quadRenderer.enabled = false;
                active = true;
                return;
            }
            webcam = new WebCamTexture();
        }
        if (!webcam.isPlaying) webcam.Play();
        if (quadMat != null) quadMat.mainTexture = webcam;
        quadRenderer.enabled = true;
        active = true;
    }

    void Hide()
    {
        active = false;
        if (quad != null) quad.SetActive(false);
        if (webcam != null && webcam.isPlaying) webcam.Stop();
    }

    void LateUpdate()
    {
        if (active) PlaceQuad();
    }

    // O quadro fica a 98% da distância máxima da câmera, de frente para ela, do tamanho exato da visão (acompanha a câmera).
    void PlaceQuad()
    {
        if (quad == null || arCamera == null) return;
        var ct = arCamera.transform;
        float d = Mathf.Max(arCamera.nearClipPlane + 0.01f, arCamera.farClipPlane * 0.98f);
        float h = arCamera.orthographic ? 2f * arCamera.orthographicSize : 2f * d * Mathf.Tan(arCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float w = h * arCamera.aspect;
        quad.transform.SetPositionAndRotation(ct.position + ct.forward * d, ct.rotation);
        quad.transform.localScale = new Vector3(w, h, 1f);
    }

    // Preenche a tela inteira com a webcam, cortando o excesso (sem esticar).
    void Fit()
    {
        if (webcam == null || quadMat == null || !webcam.isPlaying || webcam.width <= 16) return;
        float screenAspect = arCamera != null ? arCamera.aspect : (float)Screen.width / Mathf.Max(1, Screen.height);
        float texAspect = (float)webcam.width / webcam.height;
        Rect r;
        if (texAspect > screenAspect)
        {
            float w = screenAspect / texAspect;
            r = new Rect(0.5f - w * 0.5f, 0f, w, 1f);
        }
        else
        {
            float h = texAspect / screenAspect;
            r = new Rect(0f, 0.5f - h * 0.5f, 1f, h);
        }
        if (webcam.videoVerticallyMirrored)
        {
            r.y += r.height;
            r.height = -r.height;
        }
        quadMat.mainTextureOffset = new Vector2(r.x, r.y);
        quadMat.mainTextureScale = new Vector2(r.width, r.height);
    }
}
#endif
