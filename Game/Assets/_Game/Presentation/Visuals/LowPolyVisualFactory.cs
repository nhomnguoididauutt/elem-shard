using Arena.Gameplay;
using UnityEngine;

namespace Arena.Presentation
{
    // Procedural Low-Poly 3D rigs (top-down 90-deg readable, URP Unlit, zero dynamic shadows) for Galaxy A12.
    public static class LowPolyVisualFactory
    {
        private static readonly Color BlobShadowColor = new Color(0.10f, 0.14f, 0.12f, 0.45f);
        private static readonly Color AccentSteel = new Color(0.84f, 0.88f, 0.94f, 1f);
        private static readonly Color AccentGold = new Color(0.98f, 0.80f, 0.22f, 1f);
        private static readonly Color SkinTone = new Color(0.96f, 0.86f, 0.76f, 1f);

        public static GameObject CreateCharacterSilhouette(
            string characterId,
            Transform parent,
            Material sharedMat,
            System.Action<Renderer, Color> applyColor,
            out Renderer bodyRenderer)
        {
            var rig = new GameObject($"LowPoly_{characterId}");
            rig.transform.SetParent(parent, false);

            GameObject shadow = CreateNoCollider(PrimitiveType.Cylinder, "BlobShadow", rig.transform, sharedMat);
            shadow.transform.localPosition = new Vector3(0f, -0.47f, 0f);
            shadow.transform.localScale = new Vector3(1.24f, 0.015f, 1.24f);
            applyColor?.Invoke(shadow.GetComponent<Renderer>(), BlobShadowColor);

            GameObject torso = CreateNoCollider(PrimitiveType.Cube, "Torso", rig.transform, sharedMat);
            torso.transform.localPosition = new Vector3(0f, -0.05f, 0f);
            torso.transform.localScale = new Vector3(0.78f, 0.72f, 0.64f);
            bodyRenderer = torso.GetComponent<Renderer>();

            GameObject head = CreateNoCollider(PrimitiveType.Sphere, "Head", rig.transform, sharedMat);
            head.transform.localPosition = new Vector3(0f, 0.52f, 0f);
            head.transform.localScale = new Vector3(0.60f, 0.58f, 0.60f);
            applyColor?.Invoke(head.GetComponent<Renderer>(), SkinTone);

            if (characterId == "NV01")
            {
                // Vanguard Knight: steel helm + crimson crest + broad pauldrons + left heater shield.
                GameObject helm = CreateNoCollider(PrimitiveType.Cube, "KnightVisor", rig.transform, sharedMat);
                helm.transform.localPosition = new Vector3(0f, 0.68f, 0.06f);
                helm.transform.localScale = new Vector3(0.64f, 0.24f, 0.64f);
                applyColor?.Invoke(helm.GetComponent<Renderer>(), AccentSteel);

                GameObject crest = CreateNoCollider(PrimitiveType.Cube, "KnightCrest", rig.transform, sharedMat);
                crest.transform.localPosition = new Vector3(0f, 0.86f, -0.04f);
                crest.transform.localScale = new Vector3(0.14f, 0.22f, 0.56f);
                applyColor?.Invoke(crest.GetComponent<Renderer>(), new Color(0.92f, 0.22f, 0.20f, 1f));

                GameObject pL = CreateNoCollider(PrimitiveType.Cube, "PauldronL", rig.transform, sharedMat);
                pL.transform.localPosition = new Vector3(-0.50f, 0.18f, 0f);
                pL.transform.localScale = new Vector3(0.32f, 0.30f, 0.48f);
                applyColor?.Invoke(pL.GetComponent<Renderer>(), AccentSteel);

                GameObject pR = CreateNoCollider(PrimitiveType.Cube, "PauldronR", rig.transform, sharedMat);
                pR.transform.localPosition = new Vector3(0.50f, 0.18f, 0f);
                pR.transform.localScale = new Vector3(0.32f, 0.30f, 0.48f);
                applyColor?.Invoke(pR.GetComponent<Renderer>(), AccentSteel);

                GameObject shield = CreateNoCollider(PrimitiveType.Cube, "ShieldArm", rig.transform, sharedMat);
                shield.transform.localPosition = new Vector3(-0.54f, 0.06f, 0.30f);
                shield.transform.localScale = new Vector3(0.14f, 0.52f, 0.48f);
                applyColor?.Invoke(shield.GetComponent<Renderer>(), AccentGold);
            }
            else if (characterId == "NV02")
            {
                // Ranger Archer: emerald hood brim + pointed hood tip + back quiver.
                GameObject hood = CreateNoCollider(PrimitiveType.Cube, "RangerBrim", rig.transform, sharedMat);
                hood.transform.localPosition = new Vector3(0f, 0.72f, 0f);
                hood.transform.localScale = new Vector3(0.76f, 0.16f, 0.76f);
                applyColor?.Invoke(hood.GetComponent<Renderer>(), new Color(0.16f, 0.58f, 0.34f, 1f));

                GameObject tip = CreateNoCollider(PrimitiveType.Cube, "HoodTip", rig.transform, sharedMat);
                tip.transform.localPosition = new Vector3(0f, 0.80f, -0.26f);
                tip.transform.localScale = new Vector3(0.38f, 0.20f, 0.44f);
                applyColor?.Invoke(tip.GetComponent<Renderer>(), new Color(0.12f, 0.44f, 0.26f, 1f));

                GameObject quiver = CreateNoCollider(PrimitiveType.Cylinder, "Quiver", rig.transform, sharedMat);
                quiver.transform.localPosition = new Vector3(0.26f, 0.18f, -0.42f);
                quiver.transform.localRotation = Quaternion.Euler(20f, 0f, -15f);
                quiver.transform.localScale = new Vector3(0.22f, 0.38f, 0.22f);
                applyColor?.Invoke(quiver.GetComponent<Renderer>(), new Color(0.58f, 0.38f, 0.18f, 1f));
            }
            else if (characterId == "NV03")
            {
                // Arcane Mage: wide-brimmed indigo wizard hat + gold band + shoulder mantle.
                GameObject brim = CreateNoCollider(PrimitiveType.Cylinder, "MageBrim", rig.transform, sharedMat);
                brim.transform.localPosition = new Vector3(0f, 0.76f, 0f);
                brim.transform.localScale = new Vector3(0.96f, 0.06f, 0.96f);
                applyColor?.Invoke(brim.GetComponent<Renderer>(), new Color(0.24f, 0.22f, 0.72f, 1f));

                GameObject cone = CreateNoCollider(PrimitiveType.Cylinder, "MageHat", rig.transform, sharedMat);
                cone.transform.localPosition = new Vector3(0f, 0.96f, -0.04f);
                cone.transform.localScale = new Vector3(0.46f, 0.28f, 0.46f);
                applyColor?.Invoke(cone.GetComponent<Renderer>(), new Color(0.32f, 0.28f, 0.86f, 1f));

                GameObject mantle = CreateNoCollider(PrimitiveType.Cube, "MageMantle", rig.transform, sharedMat);
                mantle.transform.localPosition = new Vector3(0f, 0.20f, -0.10f);
                mantle.transform.localScale = new Vector3(0.98f, 0.16f, 0.62f);
                applyColor?.Invoke(mantle.GetComponent<Renderer>(), AccentGold);
            }
            else
            {
                // Shadow Assassin: dark cowl + twin trailing violet scarf tails.
                GameObject cowl = CreateNoCollider(PrimitiveType.Cube, "AssassinCowl", rig.transform, sharedMat);
                cowl.transform.localPosition = new Vector3(0f, 0.68f, -0.02f);
                cowl.transform.localScale = new Vector3(0.64f, 0.24f, 0.66f);
                applyColor?.Invoke(cowl.GetComponent<Renderer>(), new Color(0.18f, 0.10f, 0.28f, 1f));

                GameObject scarfL = CreateNoCollider(PrimitiveType.Cube, "ScarfTailL", rig.transform, sharedMat);
                scarfL.transform.localPosition = new Vector3(-0.20f, 0.26f, -0.44f);
                scarfL.transform.localRotation = Quaternion.Euler(0f, -14f, 0f);
                scarfL.transform.localScale = new Vector3(0.18f, 0.12f, 0.68f);
                applyColor?.Invoke(scarfL.GetComponent<Renderer>(), new Color(0.62f, 0.22f, 0.88f, 1f));

                GameObject scarfR = CreateNoCollider(PrimitiveType.Cube, "ScarfTailR", rig.transform, sharedMat);
                scarfR.transform.localPosition = new Vector3(0.20f, 0.26f, -0.44f);
                scarfR.transform.localRotation = Quaternion.Euler(0f, 14f, 0f);
                scarfR.transform.localScale = new Vector3(0.18f, 0.12f, 0.68f);
                applyColor?.Invoke(scarfR.GetComponent<Renderer>(), new Color(0.62f, 0.22f, 0.88f, 1f));
            }

            return rig;
        }

        public static GameObject CreateWeaponProp(
            AttackKind attackKind,
            Transform facingPivot,
            Material sharedMat,
            System.Action<Renderer, Color> applyColor,
            string characterId = "")
        {
            var root = new GameObject($"Weapon_{characterId}_{attackKind}");
            root.transform.SetParent(facingPivot, false);

            if (attackKind == AttackKind.MeleeArc && characterId == "NV04")
            {
                // NV04 Assassin: twin short daggers gripped by left & right arms connected to shoulders.
                var sleeveCol = new Color(0.22f, 0.14f, 0.34f, 1f);
                var daggerSteel = new Color(0.86f, 0.90f, 0.96f, 1f);
                var pommelCol = new Color(0.68f, 0.26f, 0.92f, 1f);

                GameObject armR = CreateNoCollider(PrimitiveType.Cube, "ArmR", root.transform, sharedMat);
                armR.transform.localPosition = new Vector3(0.40f, 0.08f, 0.24f);
                armR.transform.localScale = new Vector3(0.18f, 0.16f, 0.44f);
                applyColor?.Invoke(armR.GetComponent<Renderer>(), sleeveCol);

                GameObject handR = CreateNoCollider(PrimitiveType.Sphere, "HandR", root.transform, sharedMat);
                handR.transform.localPosition = new Vector3(0.40f, 0.08f, 0.46f);
                handR.transform.localScale = new Vector3(0.18f, 0.16f, 0.18f);
                applyColor?.Invoke(handR.GetComponent<Renderer>(), SkinTone);

                GameObject daggerR = CreateNoCollider(PrimitiveType.Cube, "DaggerR", root.transform, sharedMat);
                daggerR.transform.localPosition = new Vector3(0.42f, 0.09f, 0.72f);
                daggerR.transform.localRotation = Quaternion.Euler(0f, -10f, 0f);
                daggerR.transform.localScale = new Vector3(0.11f, 0.10f, 0.54f);
                applyColor?.Invoke(daggerR.GetComponent<Renderer>(), daggerSteel);

                GameObject armL = CreateNoCollider(PrimitiveType.Cube, "ArmL", root.transform, sharedMat);
                armL.transform.localPosition = new Vector3(-0.40f, 0.08f, 0.22f);
                armL.transform.localScale = new Vector3(0.18f, 0.16f, 0.42f);
                applyColor?.Invoke(armL.GetComponent<Renderer>(), sleeveCol);

                GameObject handL = CreateNoCollider(PrimitiveType.Sphere, "HandL", root.transform, sharedMat);
                handL.transform.localPosition = new Vector3(-0.40f, 0.08f, 0.44f);
                handL.transform.localScale = new Vector3(0.18f, 0.16f, 0.18f);
                applyColor?.Invoke(handL.GetComponent<Renderer>(), SkinTone);

                GameObject daggerL = CreateNoCollider(PrimitiveType.Cube, "DaggerL", root.transform, sharedMat);
                daggerL.transform.localPosition = new Vector3(-0.42f, 0.09f, 0.68f);
                daggerL.transform.localRotation = Quaternion.Euler(0f, 10f, 0f);
                daggerL.transform.localScale = new Vector3(0.11f, 0.10f, 0.50f);
                applyColor?.Invoke(daggerL.GetComponent<Renderer>(), pommelCol);
            }
            else if (attackKind == AttackKind.MeleeArc)
            {
                // NV01 Knight: armored right arm + gauntlet hand gripping heavy Greatsword hilt.
                GameObject armR = CreateNoCollider(PrimitiveType.Cube, "ArmR", root.transform, sharedMat);
                armR.transform.localPosition = new Vector3(0.40f, 0.08f, 0.22f);
                armR.transform.localScale = new Vector3(0.22f, 0.18f, 0.46f);
                applyColor?.Invoke(armR.GetComponent<Renderer>(), AccentSteel);

                GameObject handR = CreateNoCollider(PrimitiveType.Sphere, "HandR", root.transform, sharedMat);
                handR.transform.localPosition = new Vector3(0.40f, 0.08f, 0.44f);
                handR.transform.localScale = new Vector3(0.20f, 0.18f, 0.20f);
                applyColor?.Invoke(handR.GetComponent<Renderer>(), AccentGold);

                GameObject guard = CreateNoCollider(PrimitiveType.Cube, "Crossguard", root.transform, sharedMat);
                guard.transform.localPosition = new Vector3(0.40f, 0.08f, 0.54f);
                guard.transform.localScale = new Vector3(0.48f, 0.14f, 0.14f);
                applyColor?.Invoke(guard.GetComponent<Renderer>(), AccentGold);

                GameObject blade = CreateNoCollider(PrimitiveType.Cube, "Greatsword", root.transform, sharedMat);
                blade.transform.localPosition = new Vector3(0.40f, 0.08f, 1.12f);
                blade.transform.localScale = new Vector3(0.18f, 0.12f, 1.12f);
                applyColor?.Invoke(blade.GetComponent<Renderer>(), AccentSteel);
            }
            else if (attackKind == AttackKind.RangedProjectile)
            {
                GameObject armL = CreateNoCollider(PrimitiveType.Cube, "ArmL", root.transform, sharedMat);
                armL.transform.localPosition = new Vector3(-0.26f, 0.10f, 0.36f);
                armL.transform.localScale = new Vector3(0.16f, 0.14f, 0.52f);
                applyColor?.Invoke(armL.GetComponent<Renderer>(), new Color(0.16f, 0.52f, 0.32f, 1f));

                GameObject bowCenter = CreateNoCollider(PrimitiveType.Cube, "BowCenter", root.transform, sharedMat);
                bowCenter.transform.localPosition = new Vector3(0f, 0.12f, 0.72f);
                bowCenter.transform.localScale = new Vector3(0.86f, 0.12f, 0.16f);
                applyColor?.Invoke(bowCenter.GetComponent<Renderer>(), new Color(0.62f, 0.40f, 0.18f, 1f));

                GameObject tipL = CreateNoCollider(PrimitiveType.Cube, "BowTipL", root.transform, sharedMat);
                tipL.transform.localPosition = new Vector3(-0.46f, 0.12f, 0.56f);
                tipL.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
                tipL.transform.localScale = new Vector3(0.14f, 0.12f, 0.34f);
                applyColor?.Invoke(tipL.GetComponent<Renderer>(), AccentGold);

                GameObject tipR = CreateNoCollider(PrimitiveType.Cube, "BowTipR", root.transform, sharedMat);
                tipR.transform.localPosition = new Vector3(0.46f, 0.12f, 0.56f);
                tipR.transform.localRotation = Quaternion.Euler(0f, -35f, 0f);
                tipR.transform.localScale = new Vector3(0.14f, 0.12f, 0.34f);
                applyColor?.Invoke(tipR.GetComponent<Renderer>(), AccentGold);
            }
            else
            {
                GameObject armR = CreateNoCollider(PrimitiveType.Cube, "ArmR", root.transform, sharedMat);
                armR.transform.localPosition = new Vector3(0.32f, 0.10f, 0.32f);
                armR.transform.localScale = new Vector3(0.16f, 0.14f, 0.46f);
                applyColor?.Invoke(armR.GetComponent<Renderer>(), new Color(0.28f, 0.24f, 0.76f, 1f));

                GameObject shaft = CreateNoCollider(PrimitiveType.Cube, "StaffShaft", root.transform, sharedMat);
                shaft.transform.localPosition = new Vector3(0.32f, 0.12f, 0.72f);
                shaft.transform.localScale = new Vector3(0.14f, 0.14f, 1.12f);
                applyColor?.Invoke(shaft.GetComponent<Renderer>(), new Color(0.42f, 0.28f, 0.16f, 1f));

                GameObject orb = CreateNoCollider(PrimitiveType.Sphere, "StaffCrystal", root.transform, sharedMat);
                orb.transform.localPosition = new Vector3(0.32f, 0.16f, 1.28f);
                orb.transform.localScale = new Vector3(0.30f, 0.30f, 0.30f);
                applyColor?.Invoke(orb.GetComponent<Renderer>(), ElementVfxPalette.GetColor(ElementType.Lightning));
            }

            return root;
        }

        public static GameObject CreateBossGolem(Transform parent, Material sharedMat, System.Action<Renderer, Color> applyColor)
        {
            var root = new GameObject("ArenaBossGolem");
            root.transform.SetParent(parent, false);

            GameObject shadow = CreateNoCollider(PrimitiveType.Cylinder, "BossBlobShadow", root.transform, sharedMat);
            shadow.transform.localPosition = new Vector3(0f, -1.04f, 0f);
            shadow.transform.localScale = new Vector3(3.4f, 0.02f, 3.4f);
            applyColor?.Invoke(shadow.GetComponent<Renderer>(), BlobShadowColor);

            GameObject body = CreateNoCollider(PrimitiveType.Cube, "BossCore", root.transform, sharedMat);
            body.transform.localScale = new Vector3(2.2f, 2.1f, 2.0f);
            applyColor?.Invoke(body.GetComponent<Renderer>(), new Color(0.76f, 0.12f, 0.22f, 1f));

            GameObject magmaCore = CreateNoCollider(PrimitiveType.Sphere, "BossMagmaCore", root.transform, sharedMat);
            magmaCore.transform.localPosition = new Vector3(0f, 1.08f, 0f);
            magmaCore.transform.localScale = new Vector3(0.95f, 0.45f, 0.95f);
            applyColor?.Invoke(magmaCore.GetComponent<Renderer>(), new Color(1.0f, 0.52f, 0.10f, 1f));

            GameObject shoulders = CreateNoCollider(PrimitiveType.Cube, "BossShoulders", root.transform, sharedMat);
            shoulders.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            shoulders.transform.localScale = new Vector3(3.0f, 0.68f, 1.42f);
            applyColor?.Invoke(shoulders.GetComponent<Renderer>(), new Color(0.38f, 0.08f, 0.16f, 1f));

            GameObject fistL = CreateNoCollider(PrimitiveType.Cube, "BossFistL", root.transform, sharedMat);
            fistL.transform.localPosition = new Vector3(-1.45f, -0.15f, 0.72f);
            fistL.transform.localScale = new Vector3(0.76f, 0.76f, 0.86f);
            applyColor?.Invoke(fistL.GetComponent<Renderer>(), new Color(0.55f, 0.14f, 0.22f, 1f));

            GameObject fistR = CreateNoCollider(PrimitiveType.Cube, "BossFistR", root.transform, sharedMat);
            fistR.transform.localPosition = new Vector3(1.45f, -0.15f, 0.72f);
            fistR.transform.localScale = new Vector3(0.76f, 0.76f, 0.86f);
            applyColor?.Invoke(fistR.GetComponent<Renderer>(), new Color(0.55f, 0.14f, 0.22f, 1f));

            GameObject crown = CreateNoCollider(PrimitiveType.Cylinder, "BossCrown", root.transform, sharedMat);
            crown.transform.localPosition = new Vector3(0f, 1.38f, 0f);
            crown.transform.localScale = new Vector3(1.18f, 0.32f, 1.18f);
            applyColor?.Invoke(crown.GetComponent<Renderer>(), AccentGold);

            GameObject hornL = CreateNoCollider(PrimitiveType.Cube, "BossHornL", root.transform, sharedMat);
            hornL.transform.localPosition = new Vector3(-0.78f, 1.52f, 0.12f);
            hornL.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);
            hornL.transform.localScale = new Vector3(0.24f, 0.56f, 0.24f);
            applyColor?.Invoke(hornL.GetComponent<Renderer>(), AccentGold);

            GameObject hornR = CreateNoCollider(PrimitiveType.Cube, "BossHornR", root.transform, sharedMat);
            hornR.transform.localPosition = new Vector3(0.78f, 1.52f, 0.12f);
            hornR.transform.localRotation = Quaternion.Euler(0f, 0f, -25f);
            hornR.transform.localScale = new Vector3(0.24f, 0.56f, 0.24f);
            applyColor?.Invoke(hornR.GetComponent<Renderer>(), AccentGold);

            return root;
        }

        public static Texture2D CreateTiledFloorTexture()
        {
            // UX-010: Clean flat warm-beige floor (no dark grid tiles) for high readability of EXP, projectiles, and labels.
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "ArenaBeigeFloorTex",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var beigeCol = new Color32(239, 230, 213, 255);
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = beigeCol;
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        public static GameObject CreateBeveledWall(
            string name,
            Vector3 centerPos,
            float width,
            float height,
            float depth,
            Transform parent,
            Material wallMat,
            System.Action<Renderer, Color> applyColor)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = centerPos;

            // UX-010: Blue-teal beveled walls contrasting clearly against the beige floor.
            GameObject baseBlock = CreateNoCollider(PrimitiveType.Cube, "WallBase", root.transform, wallMat);
            baseBlock.transform.localPosition = new Vector3(0f, -height * 0.11f, 0f);
            baseBlock.transform.localScale = new Vector3(width, height * 0.78f, depth);
            applyColor?.Invoke(baseBlock.GetComponent<Renderer>(), new Color(0.12f, 0.36f, 0.47f, 1f));

            float insetW = Mathf.Max(0.2f, width - 0.24f);
            float insetD = Mathf.Max(0.2f, depth - 0.24f);
            GameObject bevelCap = CreateNoCollider(PrimitiveType.Cube, "WallBevelCap", root.transform, wallMat);
            bevelCap.transform.localPosition = new Vector3(0f, height * 0.38f, 0f);
            bevelCap.transform.localScale = new Vector3(insetW, height * 0.24f, insetD);
            applyColor?.Invoke(bevelCap.GetComponent<Renderer>(), new Color(0.18f, 0.53f, 0.65f, 1f));

            return root;
        }

        public static GameObject CreateExpCrystal(string name, Transform parent, Material mat, System.Action<Renderer, Color> applyColor)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            GameObject outer = CreateNoCollider(PrimitiveType.Cube, "CrystalBody", root.transform, mat);
            outer.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
            outer.transform.localScale = new Vector3(0.36f, 0.42f, 0.36f);
            applyColor?.Invoke(outer.GetComponent<Renderer>(), new Color(0.17f, 0.91f, 0.66f, 1f));

            GameObject core = CreateNoCollider(PrimitiveType.Cube, "CrystalCore", root.transform, mat);
            core.transform.localPosition = new Vector3(0f, 0.10f, 0f);
            core.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            core.transform.localScale = new Vector3(0.18f, 0.18f, 0.18f);
            applyColor?.Invoke(core.GetComponent<Renderer>(), new Color(0.76f, 1.0f, 0.92f, 1f));

            return root;
        }

        public static GameObject CreateRevivalHeart(string name, Transform parent, Material mat, System.Action<Renderer, Color> applyColor)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            var heartMain = new Color(1.0f, 0.24f, 0.47f, 1f);
            var heartGlow = new Color(1.0f, 0.62f, 0.76f, 1f);

            GameObject lobeL = CreateNoCollider(PrimitiveType.Sphere, "HeartLobeL", root.transform, mat);
            lobeL.transform.localPosition = new Vector3(-0.14f, 0.04f, 0.10f);
            lobeL.transform.localScale = new Vector3(0.34f, 0.28f, 0.34f);
            applyColor?.Invoke(lobeL.GetComponent<Renderer>(), heartMain);

            GameObject lobeR = CreateNoCollider(PrimitiveType.Sphere, "HeartLobeR", root.transform, mat);
            lobeR.transform.localPosition = new Vector3(0.14f, 0.04f, 0.10f);
            lobeR.transform.localScale = new Vector3(0.34f, 0.28f, 0.34f);
            applyColor?.Invoke(lobeR.GetComponent<Renderer>(), heartMain);

            GameObject tip = CreateNoCollider(PrimitiveType.Cube, "HeartTip", root.transform, mat);
            tip.transform.localPosition = new Vector3(0f, 0.02f, -0.06f);
            tip.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            tip.transform.localScale = new Vector3(0.34f, 0.24f, 0.34f);
            applyColor?.Invoke(tip.GetComponent<Renderer>(), heartGlow);

            return root;
        }

        public static GameObject CreateRevivalAltar(string name, Transform parent, Material mat, System.Action<Renderer, Color> applyColor)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            GameObject ring = CreateNoCollider(PrimitiveType.Cylinder, "AltarRing", root.transform, mat);
            ring.transform.localScale = new Vector3(1.0f, 0.04f, 1.0f);
            applyColor?.Invoke(ring.GetComponent<Renderer>(), new Color(0.98f, 0.80f, 0.24f, 1f));

            GameObject pedestal = CreateNoCollider(PrimitiveType.Cylinder, "AltarPedestal", root.transform, mat);
            pedestal.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            pedestal.transform.localScale = new Vector3(0.68f, 0.08f, 0.68f);
            applyColor?.Invoke(pedestal.GetComponent<Renderer>(), new Color(0.28f, 0.32f, 0.40f, 1f));

            GameObject core = CreateNoCollider(PrimitiveType.Cube, "AltarCore", root.transform, mat);
            core.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            core.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            core.transform.localScale = new Vector3(0.24f, 0.14f, 0.24f);
            applyColor?.Invoke(core.GetComponent<Renderer>(), new Color(1.0f, 0.94f, 0.62f, 1f));

            return root;
        }

        public static GameObject CreateShieldBubble(Transform parent, Material mat, System.Action<Renderer, Color> applyColor)
        {
            // UX-012: Distinct cyan-gold shield ring surrounding the character (separate from SelfRing & NV04 stealth).
            GameObject shield = CreateNoCollider(PrimitiveType.Cylinder, "ShieldBubble", parent, mat);
            shield.transform.localPosition = new Vector3(0f, 0.10f, 0f);
            shield.transform.localScale = new Vector3(1.38f, 0.55f, 1.38f);
            applyColor?.Invoke(shield.GetComponent<Renderer>(), new Color(0.32f, 0.88f, 1.0f, 0.42f));
            shield.SetActive(false);
            return shield;
        }

        public static GameObject CreateHitboxRing(float radius, Transform parent, Material mat, System.Action<Renderer, Color> applyColor)
        {
            // UX-014: Thin ground ring matching exact Host simulation hitbox radius.
            float diam = Mathf.Max(0.2f, radius * 2f);
            GameObject ring = CreateNoCollider(PrimitiveType.Cylinder, "HitboxRing", parent, mat);
            ring.transform.localPosition = new Vector3(0f, -0.44f, 0f);
            ring.transform.localScale = new Vector3(diam, 0.02f, diam);
            applyColor?.Invoke(ring.GetComponent<Renderer>(), new Color(0.95f, 0.26f, 0.22f, 0.85f));
            return ring;
        }

        public static GameObject CreateGhostSilhouette(Transform parent, Material mat, System.Action<Renderer, Color> applyColor)
        {
            // UX-015: Distinct floating cyan-white spirit silhouette (replaces body & weapons when Ghost).
            var ghost = new GameObject("GhostRig");
            ghost.transform.SetParent(parent, false);

            var spiritMain = new Color(0.82f, 0.96f, 1.0f, 0.85f);
            var spiritTail = new Color(0.45f, 0.86f, 1.0f, 0.65f);

            GameObject head = CreateNoCollider(PrimitiveType.Sphere, "GhostHead", ghost.transform, mat);
            head.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            head.transform.localScale = new Vector3(0.68f, 0.68f, 0.68f);
            applyColor?.Invoke(head.GetComponent<Renderer>(), spiritMain);

            GameObject tail = CreateNoCollider(PrimitiveType.Cylinder, "GhostTail", ghost.transform, mat);
            tail.transform.localPosition = new Vector3(0f, 0.04f, -0.22f);
            tail.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
            tail.transform.localScale = new Vector3(0.44f, 0.42f, 0.44f);
            applyColor?.Invoke(tail.GetComponent<Renderer>(), spiritTail);

            ghost.SetActive(false);
            return ghost;
        }

        private static Texture2D _cachedMasonryFloorTex;

        public static Texture2D GetOrCreateMasonryBeigeFloorTexture()
        {
            if (_cachedMasonryFloorTex != null)
            {
                return _cachedMasonryFloorTex;
            }

            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "MasonryBeigeFloorTex",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            // Varied staggered masonry row heights summing to 256 for seamless tiling.
            int[] rowHeights = { 32, 48, 32, 48, 32, 32, 32 };
            int[] rowYStarts = new int[rowHeights.Length];
            int accY = 0;
            for (int r = 0; r < rowHeights.Length; r++)
            {
                rowYStarts[r] = accY;
                accY += rowHeights[r];
            }

            int[][] rowSlabs =
            {
                new[] { 64, 48, 80, 64 },
                new[] { 48, 80, 64, 64 },
                new[] { 80, 64, 48, 64 },
                new[] { 64, 64, 80, 48 },
                new[] { 48, 64, 64, 80 },
                new[] { 80, 48, 64, 64 },
                new[] { 64, 80, 48, 64 }
            };

            Color baseBeige = new Color(0.91f, 0.87f, 0.78f, 1f);
            Color mortarColor = new Color(0.84f, 0.79f, 0.69f, 1f);
            var pixels = new Color32[size * size];

            for (int r = 0; r < rowHeights.Length; r++)
            {
                int y0 = rowYStarts[r];
                int rh = rowHeights[r];
                int[] slabs = rowSlabs[r];
                int xOffset = (r * 37) % size;

                for (int dy = 0; dy < rh; dy++)
                {
                    int y = y0 + dy;
                    bool isHorizontalSeam = (dy == 0 || dy == rh - 1);
                    int xCursor = 0;
                    for (int s = 0; s < slabs.Length; s++)
                    {
                        int sw = slabs[s];
                        // Subtle deterministic per-slab warm variation (+-2.2%).
                        int hash = ((r * 73) + (s * 199)) & 31;
                        float delta = ((hash / 31f) - 0.5f) * 0.044f;
                        Color slabCol = new Color(
                            Mathf.Clamp01(baseBeige.r + delta),
                            Mathf.Clamp01(baseBeige.g + (delta * 0.95f)),
                            Mathf.Clamp01(baseBeige.b + (delta * 0.85f)),
                            1f);

                        for (int dx = 0; dx < sw; dx++)
                        {
                            int x = (xCursor + dx + xOffset) % size;
                            bool isVerticalSeam = (dx == 0 || dx == sw - 1);
                            // Ultra-subtle micro-grain (+-1%).
                            int grainHash = ((x * 31) ^ (y * 17)) & 15;
                            float grain = ((grainHash / 15f) - 0.5f) * 0.018f;
                            Color c = (isHorizontalSeam || isVerticalSeam) ? mortarColor : slabCol;
                            c.r = Mathf.Clamp01(c.r + grain);
                            c.g = Mathf.Clamp01(c.g + grain);
                            c.b = Mathf.Clamp01(c.b + grain);
                            pixels[(y * size) + x] = (Color32)c;
                        }
                        xCursor += sw;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: false);
            _cachedMasonryFloorTex = tex;
            return _cachedMasonryFloorTex;
        }

        public static readonly Vector3 DirectionalProjectileHeadPosition = new Vector3(0f, 0f, 0.25f);
        public static readonly Vector3 DirectionalProjectileHeadScale = new Vector3(0.65f, 0.65f, 0.85f);
        public static readonly Vector3 DirectionalProjectileTailPosition = new Vector3(0f, 0f, -0.35f);
        public static readonly Vector3 DirectionalProjectileTailScale = new Vector3(0.32f, 0.28f, 1.05f);

        public static void ResetDirectionalProjectileRig(Transform headTf, Transform tailTf)
        {
            if (headTf != null)
            {
                headTf.localPosition = DirectionalProjectileHeadPosition;
                headTf.localScale = DirectionalProjectileHeadScale;
            }

            if (tailTf != null)
            {
                tailTf.localPosition = DirectionalProjectileTailPosition;
                tailTf.localScale = DirectionalProjectileTailScale;
            }
        }

        public static GameObject CreateDirectionalProjectileRig(string name, Transform parent, Material mat, System.Action<Renderer, Color> applyColor)
        {
            // UX-016: Bright leading core head (+Z) + tapered trailing tail (-Z) for unmistakable flight direction.
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            GameObject head = CreateNoCollider(PrimitiveType.Sphere, "ProjHead", root.transform, mat);
            applyColor?.Invoke(head.GetComponent<Renderer>(), Color.white);

            GameObject tail = CreateNoCollider(PrimitiveType.Cube, "ProjTail", root.transform, mat);
            applyColor?.Invoke(tail.GetComponent<Renderer>(), Color.white);

            ResetDirectionalProjectileRig(head.transform, tail.transform);
            return root;
        }

        public static GameObject CreateK2PreviewRig(Transform parent, Material mat, System.Action<Renderer, Color> applyColor)
        {
            // UX-004: Ground aim preview (range line + target ring) for PC experimental aiming.
            var root = new GameObject("K2AimPreview");
            root.transform.SetParent(parent, false);

            GameObject line = CreateNoCollider(PrimitiveType.Cube, "PreviewLine", root.transform, mat);
            line.transform.localPosition = new Vector3(0f, 0.08f, 3.0f);
            line.transform.localScale = new Vector3(0.35f, 0.03f, 6.0f);
            applyColor?.Invoke(line.GetComponent<Renderer>(), new Color(0.20f, 0.85f, 1.0f, 0.45f));

            GameObject ring = CreateNoCollider(PrimitiveType.Cylinder, "PreviewRing", root.transform, mat);
            ring.transform.localPosition = new Vector3(0f, 0.09f, 6.0f);
            ring.transform.localScale = new Vector3(2.4f, 0.03f, 2.4f);
            applyColor?.Invoke(ring.GetComponent<Renderer>(), new Color(1.0f, 0.82f, 0.22f, 0.55f));

            root.SetActive(false);
            return root;
        }

        // Tapered curved slash ribbon mesh (8 segments, 16 tris) following blade base -> tip arc, clearly visible on beige floor.
        public static Mesh CreateSlashArcMesh(float innerRadius = 0.45f, float outerRadius = 1.65f, float sweepDegrees = 115f, int segments = 8)
        {
            int segs = Mathf.Clamp(segments, 4, 16);
            int vertCount = (segs + 1) * 2;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[segs * 6];

            float halfRad = sweepDegrees * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float angle = Mathf.Lerp(-halfRad, halfRad, t);
                // Taper width sharply at trailing tail (t=0) and widest near leading blade edge (t=1).
                float widthScale = Mathf.Lerp(0.12f, 1.0f, t * t);
                float rOut = outerRadius;
                float rIn = Mathf.Lerp(rOut - 0.08f, innerRadius, widthScale);

                float sinA = Mathf.Sin(angle);
                float cosA = Mathf.Cos(angle);
                verts[i * 2] = new Vector3(sinA * rIn, 0f, cosA * rIn);
                verts[(i * 2) + 1] = new Vector3(sinA * rOut, 0f, cosA * rOut);
                uvs[i * 2] = new Vector2(t, 0f);
                uvs[(i * 2) + 1] = new Vector2(t, 1f);

                if (i < segs)
                {
                    int b = i * 2;
                    int ti = i * 6;
                    tris[ti] = b;
                    tris[ti + 1] = b + 1;
                    tris[ti + 2] = b + 2;
                    tris[ti + 3] = b + 1;
                    tris[ti + 4] = b + 3;
                    tris[ti + 5] = b + 2;
                }
            }

            var mesh = new Mesh { name = "ProceduralSlashArcMesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        private static GameObject CreateNoCollider(PrimitiveType primitive, string name, Transform parent, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            go.transform.SetParent(parent, false);
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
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
