using UnityEngine;

/// <summary>Attach to a UI button and call LoadScene from its OnClick event.</summary>
public sealed class FadeSceneButton : MonoBehaviour
{
    [SerializeField] private string sceneName;
    [SerializeField, Min(0f)] private float fadeDuration = 0.5f;

    public void LoadScene()
    {
        FadeTransitionManager.LoadScene(sceneName, fadeDuration);
    }

    public void LoadSceneByName(string targetSceneName)
    {
        FadeTransitionManager.LoadScene(targetSceneName, fadeDuration);
    }
}
