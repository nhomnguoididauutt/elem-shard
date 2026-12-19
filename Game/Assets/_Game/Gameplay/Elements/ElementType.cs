namespace Arena.Gameplay
{
    public enum ElementType : byte
    {
        None = 0,
        Fire = 1,
        Ice = 2,
        Lightning = 3,
        Wind = 4,
        Poison = 5,
        Earth = 6,
        Light = 7,
        Dark = 8
    }

    public static class ElementMatrix
    {
        public static bool AreOpposing(ElementType a, ElementType b)
        {
            if (a == ElementType.None || b == ElementType.None || a == b)
            {
                return false;
            }

            return (a == ElementType.Fire && b == ElementType.Ice) ||
                   (a == ElementType.Ice && b == ElementType.Fire) ||
                   (a == ElementType.Lightning && b == ElementType.Wind) ||
                   (a == ElementType.Wind && b == ElementType.Lightning) ||
                   (a == ElementType.Poison && b == ElementType.Earth) ||
                   (a == ElementType.Earth && b == ElementType.Poison) ||
                   (a == ElementType.Light && b == ElementType.Dark) ||
                   (a == ElementType.Dark && b == ElementType.Light);
        }

        public static string ToDisplayName(this ElementType element)
        {
            return element switch
            {
                ElementType.Fire => "Hỏa",
                ElementType.Ice => "Băng",
                ElementType.Lightning => "Lôi",
                ElementType.Wind => "Phong",
                ElementType.Poison => "Độc",
                ElementType.Earth => "Thổ",
                ElementType.Light => "Ánh sáng",
                ElementType.Dark => "Bóng tối",
                _ => "Trống"
            };
        }
    }
}
