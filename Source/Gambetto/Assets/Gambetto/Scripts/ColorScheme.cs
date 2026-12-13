using UnityEngine;

namespace Gambetto.Scripts
{
    public class ColorScheme : MonoBehaviour
    {
        [SerializeField]
        public Material transitionMaterial;

        [SerializeField]
        private Color trasitionColor;

        [SerializeField]
        public Material fogMaterial;

        [SerializeField]
        private Color fogColor;

        [SerializeField]
        public Material endLevelMaterial;

        [SerializeField]
        private Color endLevelColor;

        [SerializeField]
        public Material selectedSquareMaterial;

        [SerializeField]
        private Color selectedSquareColor;

        [SerializeField]
        [Min(0)]
        private float selectedSquareColorIntensity;

        [SerializeField]
        public Material lateralMaterial;

        [SerializeField]
        private Color lateralColor;

        [SerializeField]
        public Material lightMaterial;

        [SerializeField]
        private Color lightColor;

        [SerializeField]
        public Material darkMaterial;

        [SerializeField]
        private Color darkColor;

        public bool liveEdit;

        private void Start()
        {
#if UNITY_EDITOR
            SnapshotMaterials();
#endif
            UpdateMaterialColors(); // Initialize material colors
        }

#if UNITY_EDITOR
        // The colors below are written into the shared material assets. In a build that only
        // lasts for the session, but in the editor it would permanently change the .mat files,
        // so we keep a copy of each material and put it back when this object goes away.
        private readonly System.Collections.Generic.List<(Material asset, Material copy)> _snapshots = new();

        private void SnapshotMaterials()
        {
            _snapshots.Clear();
            foreach (var mat in new[] { transitionMaterial, fogMaterial, endLevelMaterial, selectedSquareMaterial, lateralMaterial, lightMaterial, darkMaterial })
            {
                if (mat != null && !_snapshots.Exists(s => s.asset == mat))
                    _snapshots.Add((mat, new Material(mat)));
            }
        }

        private void OnDestroy()
        {
            foreach (var (asset, copy) in _snapshots)
            {
                if (asset != null && copy != null)
                    asset.CopyPropertiesFromMaterial(copy);
                Destroy(copy);
            }
            _snapshots.Clear();
        }
#endif

        private void Update()
        {
            if (liveEdit)
            {
                UpdateMaterialColors();
            }
        }

        private void UpdateMaterialColors()
        {
            transitionMaterial.color = trasitionColor;
            fogMaterial.SetColor("_FogColor", fogColor);
            endLevelMaterial.color = endLevelColor;
            lateralMaterial.color = lateralColor;
            lightMaterial.color = lightColor;
            darkMaterial.color = darkColor;

            //change emission color
            selectedSquareMaterial.SetColor(
                "_EmissionColor",
                selectedSquareColor * selectedSquareColorIntensity
            );
        }
    }
}
