using Arena.Gameplay;
using UnityEngine;

namespace Arena.Presentation
{
    public readonly struct ElementalVfxSpec
    {
        public ElementType Element { get; }
        public Color PrimaryColor { get; }
        public Vector3 ProjectileScaleFactor { get; }
        public Vector3 ImpactScaleFactor { get; }
        public float ImpactDurationSeconds { get; }

        public ElementalVfxSpec(ElementType element, Color primaryColor, Vector3 projectileScaleFactor, Vector3 impactScaleFactor, float impactDurationSeconds)
        {
            Element = element;
            PrimaryColor = primaryColor;
            ProjectileScaleFactor = projectileScaleFactor;
            ImpactScaleFactor = impactScaleFactor;
            ImpactDurationSeconds = impactDurationSeconds;
        }
    }

    // 8-element visual differentiation (shape + color + clutter-free duration) per contexttree Step 5.4/5.6.
    public static class ElementalVfxCatalog
    {
        public static ElementalVfxSpec GetForElement(ElementType element)
        {
            Color c = ElementVfxPalette.GetColor(element);
            return element switch
            {
                ElementType.Fire => new ElementalVfxSpec(element, c, new Vector3(1.45f, 1.35f, 1.60f), new Vector3(2.2f, 0.08f, 2.2f), 0.28f),
                ElementType.Ice => new ElementalVfxSpec(element, c, new Vector3(0.62f, 0.55f, 2.25f), new Vector3(1.9f, 0.08f, 1.9f), 0.30f),
                ElementType.Lightning => new ElementalVfxSpec(element, c, new Vector3(0.42f, 0.42f, 2.90f), new Vector3(1.6f, 0.12f, 1.6f), 0.18f),
                ElementType.Wind => new ElementalVfxSpec(element, c, new Vector3(2.20f, 0.42f, 0.78f), new Vector3(2.1f, 0.06f, 2.1f), 0.24f),
                ElementType.Poison => new ElementalVfxSpec(element, c, new Vector3(0.75f, 0.65f, 1.85f), new Vector3(2.0f, 0.07f, 2.0f), 0.32f),
                ElementType.Earth => new ElementalVfxSpec(element, c, new Vector3(1.35f, 1.15f, 1.35f), new Vector3(2.3f, 0.10f, 2.3f), 0.30f),
                ElementType.Light => new ElementalVfxSpec(element, c, new Vector3(0.48f, 0.48f, 2.80f), new Vector3(2.0f, 0.08f, 2.0f), 0.22f),
                ElementType.Dark => new ElementalVfxSpec(element, c, new Vector3(1.25f, 1.25f, 1.25f), new Vector3(2.1f, 0.09f, 2.1f), 0.28f),
                _ => new ElementalVfxSpec(ElementType.None, c, new Vector3(0.85f, 0.85f, 1.60f), new Vector3(1.4f, 0.06f, 1.4f), 0.20f)
            };
        }

        public static ElementType GetElementForK2Delivery(K2DeliveryKind kind)
        {
            return kind switch
            {
                K2DeliveryKind.ProjectileExplosive => ElementType.Fire,
                K2DeliveryKind.GroundLineDot => ElementType.Fire,
                K2DeliveryKind.ProjectileSlow => ElementType.Ice,
                K2DeliveryKind.SelfAuraFreeze => ElementType.Ice,
                K2DeliveryKind.LineInstant => ElementType.Lightning,
                K2DeliveryKind.ChainLightning => ElementType.Lightning,
                K2DeliveryKind.ProjectileKnockback => ElementType.Earth,
                K2DeliveryKind.ConeSlow => ElementType.Earth,
                K2DeliveryKind.ProjectilePierce => ElementType.Wind,
                K2DeliveryKind.GroundVortex => ElementType.Wind,
                K2DeliveryKind.ProjectilePoison => ElementType.Poison,
                K2DeliveryKind.DelayedRootArea => ElementType.Poison,
                K2DeliveryKind.SelfShield => ElementType.Light,
                K2DeliveryKind.ProjectileLifeSteal => ElementType.Dark,
                K2DeliveryKind.GroundDarkDebuff => ElementType.Dark,
                _ => ElementType.None
            };
        }
    }
}
