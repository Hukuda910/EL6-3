using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Provides a screen fade when changing scenes. The overlay is created automatically
/// and survives scene loads, so this can be used from any scene.
/// </summary>
public sealed class FadeTransitionManager : MonoBehaviour
{
    private const float DefaultFadeDuration = 0.5f;
    private static FadeTransitionManager instance;

    private Image fadeImage;
    private bool isTransitioning;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateAtStartup()
    {
        if (instance != null)
        {
            return;
        }

        var managerObject = new GameObject(nameof(FadeTransitionManager));
        instance = managerObject.AddComponent<FadeTransitionManager>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        CreateFadeOverlay();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            instance = null;
        }
    }

    /// <summary>Starts a fade-out, loads the named scene, then fades back in.</summary>
    public static void LoadScene(string sceneName, float fadeDuration = DefaultFadeDuration)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogError("FadeTransitionManager.LoadScene requires a scene name.");
            return;
        }

        if (instance == null)
        {
            CreateAtStartup();
        }

        if (instance != null)
        {
            instance.BeginTransition(sceneName, Mathf.Max(0f, fadeDuration));
        }
    }

    private void CreateFadeOverlay()
    {
        var canvasObject = new GameObject("Fade Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;

        var imageObject = new GameObject("Fade", typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(canvasObject.transform, false);

        var rectTransform = imageObject.GetComponent<RectTransform>();
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;

        fadeImage = imageObject.GetComponent<Image>();
        fadeImage.color = Color.black;
        fadeImage.raycastTarget = true;
        SetAlpha(1f);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (fadeImage != null && !isTransitioning)
        {
            SetAlpha(1f);
            StartCoroutine(Fade(1f, 0f, DefaultFadeDuration));
        }
    }

    private void BeginTransition(string sceneName, float fadeDuration)
    {
        if (isTransitioning)
        {
            return;
        }

        StartCoroutine(Transition(sceneName, fadeDuration));
    }

    private IEnumerator Transition(string sceneName, float fadeDuration)
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"Scene '{sceneName}' is not available in Build Settings / Build Profiles.");
            yield break;
        }

        isTransitioning = true;
        yield return Fade(0f, 1f, fadeDuration);

        AsyncOperation loadOperation = SceneManager.LoadSceneAsync(sceneName);
        if (loadOperation == null)
        {
            Debug.LogError($"Could not load scene '{sceneName}'. Add it to Build Settings / Build Profiles.");
            yield return Fade(1f, 0f, fadeDuration);
            isTransitioning = false;
            yield break;
        }

        yield return loadOperation;
        yield return Fade(1f, 0f, fadeDuration);
        isTransitioning = false;
    }

    private IEnumerator Fade(float startAlpha, float endAlpha, float duration)
    {
        if (fadeImage == null)
        {
            yield break;
        }

        fadeImage.raycastTarget = true;
        if (duration <= 0f)
        {
            SetAlpha(endAlpha);
        }
        else
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                SetAlpha(Mathf.Lerp(startAlpha, endAlpha, elapsed / duration));
                yield return null;
            }

            SetAlpha(endAlpha);
        }

        fadeImage.raycastTarget = endAlpha > 0f;
    }

    private void SetAlpha(float alpha)
    {
        if (fadeImage == null)
        {
            return;
        }

        Color color = fadeImage.color;
        color.a = alpha;
        fadeImage.color = color;
    }
}
