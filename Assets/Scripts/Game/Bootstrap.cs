using UnityEngine;

namespace Qvar.Game
{
    /// <summary>
    /// Spustí prototyp v jakékoli scéně: po stisku Play vytvoří GameController, pokud ve scéně žádný není.
    /// Díky tomu projekt nepotřebuje ručně skládanou scénu.
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (Object.FindObjectOfType<GameController>() != null) return;
            new GameObject("Qvar Game").AddComponent<GameController>();
        }
    }
}
