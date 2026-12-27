using Unity.Netcode;
using UnityEngine;

namespace RRPlay
{
    // Keep these fields as they are: the built scene stores them, and play.sh swaps this DLL without a new build
    public class Boot : MonoBehaviour
    {
        public NetworkPrefabsList prefabs;
        public ScriptableObject[] settings;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            gameObject.AddComponent<Session>().Begin(this);
        }
    }
}
