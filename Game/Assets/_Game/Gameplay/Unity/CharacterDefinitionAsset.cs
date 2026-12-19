using Arena.Gameplay;
using UnityEngine;

namespace Arena.Gameplay.Unity
{
    [CreateAssetMenu(fileName = "CharacterDefinition", menuName = "Arena/Gameplay/CharacterDefinition")]
    public sealed class CharacterDefinitionAsset : ScriptableObject
    {
        [SerializeField] private string _id = "NV01";
        [SerializeField] private string _displayName = "Kiếm sĩ";
        [SerializeField] private AttackKind _attackKind = AttackKind.MeleeArc;
        [SerializeField] private K1Kind _k1Kind = K1Kind.Shield;
        [SerializeField] private string _primaryColorHex = "#E04A3F";
        [SerializeField] private float _projectileRadius = 0.4f;
        [SerializeField] private float _splashRadius = 0f;
        [SerializeField] private float _k1CooldownSeconds = 8f;

        [Header("Base Stats (19)")]
        [SerializeField] private float _maxHp = 150f;
        [SerializeField] private float _armor = 10f;
        [SerializeField] private float _hpRegen = 0f;
        [SerializeField] private float _lifeSteal = 0f;
        [SerializeField] private float _attackDamage = 20f;
        [SerializeField] private float _attackSpeed = 1.2f;
        [SerializeField] private float _critChance = 0.05f;
        [SerializeField] private float _critDamage = 1.5f;
        [SerializeField] private float _moveSpeed = 5.0f;
        [SerializeField] private float _projectileSpeed = 10f;
        [SerializeField] private float _projectileCount = 1f;
        [SerializeField] private float _attackRange = 2.4f;
        [SerializeField] private float _projectilePierce = 0f;
        [SerializeField] private float _skillDamage = 30f;
        [SerializeField] private float _cooldownReduction = 0f;
        [SerializeField] private float _areaSize = 1.0f;
        [SerializeField] private float _expBonus = 0f;
        [SerializeField] private float _expPickupRadius = 2.0f;
        [SerializeField] private float _rarityLuck = 0f;

        public void CopyFrom(CharacterDefinition def)
        {
            _id = def.Id;
            _displayName = def.DisplayName;
            _attackKind = def.AttackKind;
            _k1Kind = def.K1Kind;
            _primaryColorHex = def.PrimaryColorHex;
            _projectileRadius = def.ProjectileRadius;
            _splashRadius = def.SplashRadius;
            _k1CooldownSeconds = def.K1CooldownSeconds;

            _maxHp = def.BaseStats[(int)StatId.MaxHp];
            _armor = def.BaseStats[(int)StatId.Armor];
            _hpRegen = def.BaseStats[(int)StatId.HpRegen];
            _lifeSteal = def.BaseStats[(int)StatId.LifeSteal];
            _attackDamage = def.BaseStats[(int)StatId.AttackDamage];
            _attackSpeed = def.BaseStats[(int)StatId.AttackSpeed];
            _critChance = def.BaseStats[(int)StatId.CritChance];
            _critDamage = def.BaseStats[(int)StatId.CritDamage];
            _moveSpeed = def.BaseStats[(int)StatId.MoveSpeed];
            _projectileSpeed = def.BaseStats[(int)StatId.ProjectileSpeed];
            _projectileCount = def.BaseStats[(int)StatId.ProjectileCount];
            _attackRange = def.BaseStats[(int)StatId.AttackRange];
            _projectilePierce = def.BaseStats[(int)StatId.ProjectilePierce];
            _skillDamage = def.BaseStats[(int)StatId.SkillDamage];
            _cooldownReduction = def.BaseStats[(int)StatId.CooldownReduction];
            _areaSize = def.BaseStats[(int)StatId.AreaSize];
            _expBonus = def.BaseStats[(int)StatId.ExpBonus];
            _expPickupRadius = def.BaseStats[(int)StatId.ExpPickupRadius];
            _rarityLuck = def.BaseStats[(int)StatId.RarityLuck];
        }

        public CharacterDefinition ToDefinition()
        {
            float[] stats = CharacterDefinition.CreateStatArray(
                _maxHp, _armor, _hpRegen, _lifeSteal,
                _attackDamage, _attackSpeed, _critChance, _critDamage,
                _moveSpeed, _projectileSpeed, _projectileCount, _attackRange, _projectilePierce,
                _skillDamage, _cooldownReduction, _areaSize,
                _expBonus, _expPickupRadius, _rarityLuck
            );

            return new CharacterDefinition(
                _id,
                _displayName,
                _attackKind,
                _k1Kind,
                _primaryColorHex,
                stats,
                _projectileRadius,
                _splashRadius,
                _k1CooldownSeconds
            );
        }
    }
}
