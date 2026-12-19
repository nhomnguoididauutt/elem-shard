using Arena.Gameplay;
using UnityEngine;

namespace Arena.Presentation
{
    // Procedural Low-Poly 3D rigs (< 300 tris/character, URP Unlit, zero dynamic shadows) for Galaxy A12 compatibility.
    public static class LowPolyVisualFactory
    {
        private static readonly Color BlobShadowColor = new Color(0.10f, 0.14f, 0.12f, 0.45f);
        private static readonly Color AccentSteel = new Color(0.84f, 0.88f, 0.94f, 1f);
        private static readonly Color BossCrownColor = new Color(0.98f, 0.80f, 0.22f, 1f);

        public static GameObject CreateCharacterSilhouette(
            string characterId,
            Transform parent,
            Material sharedMat,
            System.Action<Renderer, Color> applyColor,
            out Renderer bodyRenderer)
        {
            var rig = new GameObject($"LowPoly_{characterId}");
            rig.transform.SetParent(parent, false);

            // Grounded flat blob shadow disc instead of expensive dynamic shadows.
            GameObject shadow = CreateNoCollider(PrimitiveType.Cylinder, "BlobShadow", rig.transform, sharedMat);
            shadow.transform.localPosition = new Vector3(0f, -0.47f, 0f);
            shadow.transform.localScale = new Vector3(1.18f, 0.015f, 1.18f);
            applyColor?.Invoke(shadow.GetComponent<Renderer>(), BlobShadowColor);

            // Main torso block.
            GameObject torso = CreateNoCollider(PrimitiveType.Cube, "Torso", rig.transform, sharedMat);
            torso.transform.localPosition = new Vector3(0f, -0.05f, 0f);
            torso.transform.localScale = new Vector3(0.76f, 0.72f, 0.62f);
            bodyRenderer = torso.GetComponent<Renderer>();

            // Head sphere.
            GameObject head = CreateNoCollider(PrimitiveType.Sphere, "Head", rig.transform, sharedMat);
            head.transform.localPosition = new Vector3(0f, 0.50f, 0f);
            head.transform.localScale = new Vector3(0.56f, 0.56f, 0.56f);
            applyColor?.Invoke(head.GetComponent<Renderer>(), new Color(0.96f, 0.86f, 0.76f, 1f));

            // Archetype-distinct low-poly headgear / cape silhouette.
            if (characterId == "NV01")
            {
                GameObject helm = CreateNoCollider(PrimitiveType.Cube, "KnightVisor", rig.transform, sharedMat);
                helm.transform.localPosition = new Vector3(0f, 0.68f, 0.08f);
                helm.transform.localScale = new Vector3(0.58f, 0.22f, 0.58f);
                applyColor?.Invoke(helm.GetComponent<Renderer>(), AccentSteel);
            }
            else if (characterId == "NV02")
            {
                GameObject hood = CreateNoCollider(PrimitiveType.Cube, "RangerBrim", rig.transform, sharedMat);
                hood.transform.localPosition = new Vector3(0f, 0.72f, 0f);
                hood.transform.localScale = new Vector3(0.72f, 0.14f, 0.72f);
                applyColor?.Invoke(hood.GetComponent<Renderer>(), new Color(0.18f, 0.56f, 0.34f, 1f));
            }
            else if (characterId == "NV03")
            {
                GameObject hat = CreateNoCollider(PrimitiveType.Cylinder, "MageHat", rig.transform, sharedMat);
                hat.transform.localPosition = new Vector3(0f, 0.82f, 0f);
                hat.transform.localScale = new Vector3(0.68f, 0.26f, 0.68f);
                applyColor?.Invoke(hat.GetComponent<Renderer>(), new Color(0.30f, 0.26f, 0.76f, 1f));
            }
            else
            {
                GameObject scarf = CreateNoCollider(PrimitiveType.Cube, "AssassinScarf", rig.transform, sharedMat);
                scarf.transform.localPosition = new Vector3(0f, 0.32f, -0.26f);
                scarf.transform.localScale = new Vector3(0.46f, 0.18f, 0.54f);
                applyColor?.Invoke(scarf.GetComponent<Renderer>(), new Color(0.20f, 0.12f, 0.26f, 1f));
            }

            return rig;
        }

        public static GameObject CreateWeaponProp(
            AttackKind attackKind,
            Transform facingPivot,
            Material sharedMat,
            System.Action<Renderer, Color> applyColor)
        {
            GameObject weapon = CreateNoCollider(PrimitiveType.Cube, "WeaponProp", facingPivot, sharedMat);
            if (attackKind == AttackKind.MeleeArc)
            {
                weapon.transform.localPosition = new Vector3(0.32f, 0.05f, 0.68f);
                weapon.transform.localScale = new Vector3(0.14f, 0.16f, 1.05f);
                applyColor?.Invoke(weapon.GetComponent<Renderer>(), AccentSteel);
            }
            else if (attackKind == AttackKind.RangedProjectile)
            {
                weapon.transform.localPosition = new Vector3(0f, 0.1f, 0.66f);
                weapon.transform.localScale = new Vector3(0.72f, 0.14f, 0.18f);
                applyColor?.Invoke(weapon.GetComponent<Renderer>(), new Color(0.62f, 0.42f, 0.22f, 1f));
            }
            else
            {
                weapon.transform.localPosition = new Vector3(0.28f, 0.12f, 0.68f);
                weapon.transform.localScale = new Vector3(0.16f, 0.16f, 0.96f);
                applyColor?.Invoke(weapon.GetComponent<Renderer>(), ElementVfxPalette.GetColor(ElementType.Lightning));
            }

            return weapon;
        }

        public static GameObject CreateBossGolem(Transform parent, Material sharedMat, System.Action<Renderer, Color> applyColor)
        {
            var root = new GameObject("ArenaBossGolem");
            root.transform.SetParent(parent, false);

            GameObject shadow = CreateNoCollider(PrimitiveType.Cylinder, "BossBlobShadow", root.transform, sharedMat);
            shadow.transform.localPosition = new Vector3(0f, -1.04f, 0f);
            shadow.transform.localScale = new Vector3(3.1f, 0.02f, 3.1f);
            applyColor?.Invoke(shadow.GetComponent<Renderer>(), BlobShadowColor);

            GameObject body = CreateNoCollider(PrimitiveType.Cube, "BossCore", root.transform, sharedMat);
            body.transform.localScale = new Vector3(2.2f, 2.1f, 2.0f);
            applyColor?.Invoke(body.GetComponent<Renderer>(), new Color(0.82f, 0.14f, 0.24f, 1f));

            GameObject shoulders = CreateNoCollider(PrimitiveType.Cube, "BossShoulders", root.transform, sharedMat);
            shoulders.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            shoulders.transform.localScale = new Vector3(2.8f, 0.65f, 1.35f);
            applyColor?.Invoke(shoulders.GetComponent<Renderer>(), new Color(0.45f, 0.08f, 0.16f, 1f));

            GameObject crown = CreateNoCollider(PrimitiveType.Cylinder, "BossCrown", root.transform, sharedMat);
            crown.transform.localPosition = new Vector3(0f, 1.32f, 0f);
            crown.transform.localScale = new Vector3(1.1f, 0.34f, 1.1f);
            applyColor?.Invoke(crown.GetComponent<Renderer>(), BossCrownColor);

            return root;
        }

        private static GameObject CreateNoCollider(PrimitiveType primitive, string name, Transform parent, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            go.transform.SetParent(parent, false);
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            return go;
        }
    }
}
