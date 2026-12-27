using UnityEngine;

namespace ProjectStealth
{
    /// Materials shared by all effects. MissionBuilder fills it in.
    public class EffectsLibrary : MonoBehaviour
    {
        public Mesh quad;
        public Material particle, smoke, flash, bulletHole, bloodPool, scorch, xray, heat;
        public Material[] bloodSplats;
        [Tooltip("Fireball, standing flames, heavy smoke, raw flesh, lightning.")]
        public Material fire, flame, heavySmoke, gore, bolt, rubble, scorchSolid, white, ember, brass, glassCrack, deadScreen, highlight;
        public Mesh lump;
        public GameObject rockPrefab, grenadePrefab;

        void Awake() { Fx.Lib = this; }

        public Material Splat() => bloodSplats[Random.Range(0, bloodSplats.Length)];
        [Header("What is inside a head")]
        public BodyPiece[] skullBones, meat, brain;
        public BodyPiece stump;
    }
}
