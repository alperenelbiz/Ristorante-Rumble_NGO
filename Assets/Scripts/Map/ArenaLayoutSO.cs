using System;
using UnityEngine;

namespace RistoranteRumble
{
    [Serializable]
    public class ArenaBlock
    {
        public string name;
        [Tooltip("Where the block starts, in metres. The blue half is x > 0, the street is x = 0, y = 0 is the floor.")]
        public Vector3 min;
        [Tooltip("Where the block ends, in metres.")]
        public Vector3 max;
        public Material material;
        [Tooltip("Colour of the copy on the red side. Empty = the same material.")]
        public Material mirroredMaterial;
        [Tooltip("Off only for blocks that stand on the centre line and are symmetric themselves.")]
        public bool mirrored = true;

        public Vector3 Center => (min + max) * 0.5f;
        public Vector3 Size => max - min;
    }

    /// <summary>
    /// The blocks of the night arena, written down for the blue half only, so both halves are always equal.
    /// After a change: Tools > Night Arena > Build Prefab, then Bake NavMesh.
    /// </summary>
    [CreateAssetMenu(fileName = "ArenaLayout", menuName = "RistoranteRumble/ArenaLayout")]
    public class ArenaLayoutSO : ScriptableObject
    {
        [Tooltip("Without friction players do not hang on walls they jump against.")]
        public PhysicsMaterial surface;
        [Tooltip("Heights that work: 1.1 cover, 2.2 or more to block the view, doors 2.4 high and 1.5 wide.")]
        public ArenaBlock[] blocks = Array.Empty<ArenaBlock>();
    }
}
