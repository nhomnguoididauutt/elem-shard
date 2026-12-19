using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Arena.Core;

namespace Arena.Gameplay
{
    public static class CardCatalog
    {
        public static readonly IReadOnlyList<CardDefinition> Passives;
        public static readonly IReadOnlyList<CardDefinition> K2Skills;
        public static readonly IReadOnlyList<CardDefinition> Legendaries;
        public static readonly IReadOnlyList<CardDefinition> All;

        private static readonly Dictionary<string, CardDefinition> ById = new Dictionary<string, CardDefinition>(StringComparer.OrdinalIgnoreCase);

        static CardCatalog()
        {
            var passives = new[]
            {
                new CardDefinition("P_STRENGTH", "Sức mạnh", "+10% sát thương đánh thường", CardType.Passive, CardRarity.Common),
                new CardDefinition("P_SWIFT_HANDS", "Nhanh tay", "+8% tốc đánh", CardType.Passive, CardRarity.Common),
                new CardDefinition("P_VITALITY", "Sinh lực", "+12% máu tối đa và hồi thêm phần tăng", CardType.Passive, CardRarity.Common),
                new CardDefinition("P_LIGHT_FOOT", "Chân nhẹ", "+5% tốc chạy", CardType.Passive, CardRarity.Common),
                new CardDefinition("P_MAGNET", "Thu gom", "+20% bán kính hút EXP", CardType.Passive, CardRarity.Common),
                new CardDefinition("P_REGEN", "Hồi phục", "Hồi 0.3% máu tối đa mỗi giây", CardType.Passive, CardRarity.Common),

                new CardDefinition("P_LIGHT_ARMOR", "Giáp nhẹ", "+5 giáp (trần giảm 75%)", CardType.Passive, CardRarity.Uncommon),
                new CardDefinition("P_SHARP", "Sắc bén", "+5% tỷ lệ chí mạng", CardType.Passive, CardRarity.Uncommon),
                new CardDefinition("P_DEADLY", "Đòn hiểm", "+20% sát thương chí mạng", CardType.Passive, CardRarity.Uncommon),
                new CardDefinition("P_SPELL_POWER", "Pháp lực", "+12% sát thương K1/K2", CardType.Passive, CardRarity.Uncommon),
                new CardDefinition("P_FOCUS", "Tập trung", "+8% giảm hồi chiêu K2", CardType.Passive, CardRarity.Uncommon),
                new CardDefinition("P_SCHOLAR", "Học giả", "+10% EXP nhận từ hạt", CardType.Passive, CardRarity.Uncommon),

                new CardDefinition("P_LIFESTEAL", "Hút máu", "+3% hút máu đòn đánh thường", CardType.Passive, CardRarity.Rare),
                new CardDefinition("P_MULTISHOT", "Đa đạn", "+1 đạn/đường chém phụ (40% sát thương)", CardType.Passive, CardRarity.Rare),
                new CardDefinition("P_PIERCE", "Xuyên phá", "Đánh xa xuyên +1; cận chiến mở góc quét", CardType.Passive, CardRarity.Rare),
                new CardDefinition("P_WIDE_AREA", "Lan rộng", "+12% vùng tác động kỹ năng diện rộng", CardType.Passive, CardRarity.Rare),
                new CardDefinition("P_LUCK", "May mắn", "+0.5 điểm % tỷ lệ Legendary mỗi lá", CardType.Passive, CardRarity.Rare),
                new CardDefinition("P_COLLECTOR", "Nhà sưu tầm", "x1.25 trọng số thẻ K2", CardType.Passive, CardRarity.Rare),

                new CardDefinition("P_BERSERK", "Cuồng chiến", "Máu <35%: +20% tốc đánh, +10% tốc chạy", CardType.Passive, CardRarity.Epic),
                new CardDefinition("P_HUNTER", "Thợ săn", "+20% sát thương lên mục tiêu máu <30%", CardType.Passive, CardRarity.Epic),
                new CardDefinition("P_EMERGENCY_SHIELD", "Khiên khẩn cấp", "Tụt qua 30% HP: khiên 15% MaxHP 3s (hồi 25s)", CardType.Passive, CardRarity.Epic),
                new CardDefinition("P_AFTERSHOCK", "Dư chấn", "Bấm K2 nổ 40% sát thương thường bán kính 2.5m", CardType.Passive, CardRarity.Epic),
                new CardDefinition("P_GAMBLER", "Con bạc", "Nhận 2 lượt đổi bộ 3 lá", CardType.Passive, CardRarity.Epic),
                new CardDefinition("P_PROPHET", "Tiên tri", "x1.2 trọng số Epic, x1.1 Legendary", CardType.Passive, CardRarity.Epic)
            };

            // Mapped to exact 8 BA elements: Mộc -> Poison, Quang -> Light, Ám -> Dark.
            var k2 = new[]
            {
                new CardDefinition("K2_FIREBALL", "Cầu lửa", "Bắn cầu lửa nổ 120% P (r=1.5m)", CardType.ActiveK2, CardRarity.Common, ElementType.Fire, 6f, 1.20f, 10f, 1.5f, 0f, K2DeliveryKind.ProjectileExplosive),
                new CardDefinition("K2_FIRE_TRAIL", "Vệt cháy", "Vệt lửa dài 6m 3s, 35% P/s", CardType.ActiveK2, CardRarity.Rare, ElementType.Fire, 9f, 1.05f, 6f, 1.4f, 3f, K2DeliveryKind.GroundLineDot),

                new CardDefinition("K2_ICE_NEEDLE", "Băng châm", "90% P, làm chậm 20% trong 1.5s", CardType.ActiveK2, CardRarity.Common, ElementType.Ice, 6f, 0.90f, 10f, 0.35f, 1.5f, K2DeliveryKind.ProjectileSlow, 0.20f),
                new CardDefinition("K2_FROST_RING", "Vòng băng", "Nổ quanh mình r=3m, 80% P, đóng băng 0.5s", CardType.ActiveK2, CardRarity.Rare, ElementType.Ice, 10f, 0.80f, 0f, 3.0f, 0.5f, K2DeliveryKind.SelfAuraFreeze),

                new CardDefinition("K2_LIGHTNING_BOLT", "Tia sét", "Tia 7m chặn tường, 100% P", CardType.ActiveK2, CardRarity.Common, ElementType.Lightning, 5f, 1.00f, 7f, 0.4f, 0f, K2DeliveryKind.LineInstant),
                new CardDefinition("K2_CHAIN_LIGHTNING", "Sét liên hoàn", "Lan tối đa 3 mục tiêu 100/75/55/40% P", CardType.ActiveK2, CardRarity.Epic, ElementType.Lightning, 11f, 1.00f, 7f, 3.0f, 0f, K2DeliveryKind.ChainLightning),

                new CardDefinition("K2_STONE_SHOT", "Thạch tiễn", "140% P, đẩy lùi 0.5m", CardType.ActiveK2, CardRarity.Common, ElementType.Earth, 7f, 1.40f, 8f, 0.45f, 0f, K2DeliveryKind.ProjectileKnockback, 0.5f),
                new CardDefinition("K2_QUAKE", "Địa chấn", "Hình nón 5m, 110% P, chậm 30% 1s", CardType.ActiveK2, CardRarity.Rare, ElementType.Earth, 9f, 1.10f, 5f, 2.2f, 1.0f, K2DeliveryKind.ConeSlow, 0.30f),

                new CardDefinition("K2_WIND_BLADE", "Phong nhận", "Xuyên 3 mục tiêu, 75% P", CardType.ActiveK2, CardRarity.Common, ElementType.Wind, 5f, 0.75f, 9f, 0.4f, 0f, K2DeliveryKind.ProjectilePierce, 2f),
                new CardDefinition("K2_TORNADO", "Lốc xoáy", "Lốc 2s r=2m, 45% P/s, hút nhẹ về tâm", CardType.ActiveK2, CardRarity.Epic, ElementType.Wind, 12f, 0.90f, 6f, 2.0f, 2.0f, K2DeliveryKind.GroundVortex, 2.4f),

                new CardDefinition("K2_POISON_THORN", "Gai độc", "60% P + 60% P độc trong 3s", CardType.ActiveK2, CardRarity.Uncommon, ElementType.Poison, 7f, 0.60f, 9f, 0.35f, 3.0f, K2DeliveryKind.ProjectilePoison, 0.60f),
                new CardDefinition("K2_ROOT_SNARE", "Rễ trói", "Báo hiệu 0.5s, 70% P, giữ chân 0.7s", CardType.ActiveK2, CardRarity.Rare, ElementType.Poison, 10f, 0.70f, 6f, 1.5f, 0.7f, K2DeliveryKind.DelayedRootArea, 0.5f),

                new CardDefinition("K2_LIGHT_BEAM", "Quang tiễn", "Xuyên 2 mục tiêu, 100% P", CardType.ActiveK2, CardRarity.Uncommon, ElementType.Light, 7f, 1.00f, 9f, 0.35f, 0f, K2DeliveryKind.ProjectilePierce, 1f),
                new CardDefinition("K2_LIGHT_WARD", "Hộ quang", "Khiên 120% P trong 3s (cộng lượng)", CardType.ActiveK2, CardRarity.Rare, ElementType.Light, 12f, 1.20f, 0f, 0f, 3.0f, K2DeliveryKind.SelfShield),

                new CardDefinition("K2_SHADOW_ORB", "Ám cầu", "100% P, hút máu 20% sát thương thực tế", CardType.ActiveK2, CardRarity.Uncommon, ElementType.Dark, 8f, 1.00f, 9f, 0.4f, 0f, K2DeliveryKind.ProjectileLifeSteal, 0.20f),
                new CardDefinition("K2_DARK_ZONE", "Hắc vực", "Vùng tối 3s r=2.5m, 30% P/s, giảm 15% dmg địch", CardType.ActiveK2, CardRarity.Epic, ElementType.Dark, 13f, 0.90f, 6f, 2.5f, 3.0f, K2DeliveryKind.GroundDarkDebuff, 0.15f)
            };

            var legendaries = new[]
            {
                new CardDefinition("L_REGRESSOR", "Người hồi quy", "Giữ toàn bộ bị động khi hồi sinh; mất K2", CardType.LegendaryCore, CardRarity.Legendary, isSpecialRule: true),
                new CardDefinition("L_REINCARNATOR", "Kẻ chuyển sinh", "Hồi sinh nhận +30% MaxHP, +25% dmg/K1/K2, +10% tốc chạy", CardType.LegendaryCore, CardRarity.Legendary, isSpecialRule: true),
                new CardDefinition("L_RESERVE", "Kho dự trữ", "K2 >=2 chiêu có 25% không mất kỹ năng", CardType.LegendaryCore, CardRarity.Legendary, isSpecialRule: true),
                new CardDefinition("L_DOUBLE_PICK", "Song tuyển", "2 lượt kế chọn 2 lá khác vị trí / 1 lượt lên cấp", CardType.LegendaryCore, CardRarity.Legendary, isSpecialRule: true)
            };

            Passives = new ReadOnlyCollection<CardDefinition>(passives);
            K2Skills = new ReadOnlyCollection<CardDefinition>(k2);
            Legendaries = new ReadOnlyCollection<CardDefinition>(legendaries);

            var allList = new List<CardDefinition>(passives.Length + k2.Length + legendaries.Length);
            allList.AddRange(passives);
            allList.AddRange(k2);
            allList.AddRange(legendaries);
            All = new ReadOnlyCollection<CardDefinition>(allList);

            for (int i = 0; i < allList.Count; i++)
            {
                ById[allList[i].Id] = allList[i];
            }
        }

        public static CardDefinition GetById(string cardId)
        {
            if (string.IsNullOrWhiteSpace(cardId))
            {
                return null;
            }

            return ById.TryGetValue(cardId.Trim(), out CardDefinition found) ? found : null;
        }
    }
}
