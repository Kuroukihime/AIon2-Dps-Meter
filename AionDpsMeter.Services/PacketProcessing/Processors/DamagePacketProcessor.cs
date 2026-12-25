using AionDpsMeter.Core.GameData.Services;
using AionDpsMeter.Core.Models;
using AionDpsMeter.Services.Models;
using AionDpsMeter.Services.PacketProcessing.Routing;
using AionDpsMeter.Services.PacketProcessing.Shared;
using AionDpsMeter.Services.Services.Entity;
using AionDpsMeter.Services.Services.Session;
using Microsoft.Extensions.Logging;

namespace AionDpsMeter.Services.PacketProcessing.Processors
{
    [PacketOpcode(PacketOpcodes.Damage)]
    public sealed class DamagePacketProcessor : IOpcodeProcessor
    {
        private const int CriticalDamageType = 3;
        private readonly GameDataProvider gameData;
        private readonly EntityTracker entityTracker;
        private readonly CombatSessionManager sessionManager;
        private readonly ILogger<DamagePacketProcessor> logger;

        public DamagePacketProcessor(EntityTracker entityTracker, CombatSessionManager sessionManager, ILogger<DamagePacketProcessor> logger)
        {
            this.entityTracker = entityTracker ?? throw new ArgumentNullException(nameof(entityTracker));
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
            this.gameData = GameDataProvider.Instance;
            this.sessionManager = sessionManager;
        }


        public void Process(Packet packet)
        {
            var parsed = Parse(packet.Data);
            if (!parsed.IsValid)
            {
                logger.LogDebug("04-38 parsing failed: {Result}", parsed.Result);
                return;
            }

            var playerDamage = BuildPlayerDamage(parsed.Data!);
            if (playerDamage != null)
                sessionManager.ProcessDamageEvent(playerDamage);
        }

        private PlayerDamage? BuildPlayerDamage(DamagePacketData data)
        {
            if (gameData.IsHealingSkill(data.SkillCode)) return null;
            CharacterClass? characterClass;
            if (!gameData.IsTheostone(data.SkillCode))
            {
                characterClass = gameData.GetClassBySkillCode(data.SkillCode);
                if (characterClass == null)
                {
                    logger.LogWarning("Unknown class for skill code: {SkillCode}", data.SkillCode);
                    return null;
                }
            }
            else
            {
                var player = entityTracker.GetPlayerEntity(data.ActorId);
                if (player == null)
                {
                    logger.LogWarning("Unknown player for theostone code: {SkillCode}", data.SkillCode);
                    return null;
                }
                characterClass = player.CharacterClass;
            }

            return new PlayerDamage
            {
                DateTime = data.Timestamp,
                SourceEntity = entityTracker.GetOrCreateSessionPlayer(data.ActorId, characterClass!),
                TargetEntity = entityTracker.GetOrCreateTargetEntity(data.TargetId),
                Skill = gameData.GetSkillOrDefault(data.SkillCode),
                SkillActionUid = data.SkillActionUid,
                CharacterClass = characterClass!,
                Damage = data.Damage,
                AttackSpeed = Math.Max(0, (data.AttackSpeed - 10_000d) / 1_00d),
                IsCritical = data.IsCritical,
                IsBackAttack = data.IsBackAttack,
                IsPerfect = data.IsPerfect,
                IsDoubleDamage = data.IsDoubleDamage,
                IsParry = data.IsParry,
                IsFrontAttack = data.IsFrontAttack,
                MultihitCunt = data.MultihitCount,
                MultihitDamage = data.MultihitDamageArray.Sum()
            };
        }

        private ParsedDamagePacket Parse(byte[] packet)
        {

            var reader = new PacketReader(packet);

            reader.ReadVarInt(); //len
            reader.ReadU16();    //opcode

            var targetId = reader.ReadVarInt();
            var mask = reader.ReadU16();
            if ((mask & 0x04) == 0) return Fail(PacketProcessResult.SWITH_VALUE_ERROR);
            var actorId = reader.ReadVarInt();
            if (actorId == targetId) return Fail(PacketProcessResult.ACTORID_EQUALS_TARGETID);
            var skillCode = reader.ReadU32();
            if (!DataValidationHelper.IsReasonableSkillCode((int)skillCode)) return Fail(PacketProcessResult.SKILLCODE_ERROR);

            if (gameData.GetSkillOrDefault((int)skillCode).Name.Contains("Gore"))
            {
                Console.WriteLine();
            }

            var skillActionUid = reader.ReadU8();
            if ((mask & 0x01) != 0)
            {
                reader.ReadU32();
            }
            var damageType = reader.ReadU8();
            var specialFlags = ReadSpecialBytesBlock(reader, mask);
            var rawAttackSpeed = reader.ReadVarInt();

            uint damage = 0;
            if ((mask & 0x04) != 0) damage = reader.ReadVarInt();
            if ((mask & 0x08) != 0) reader.ReadU32();
            if ((mask & 0x10) != 0) reader.ReadBit();

            int extraHitsCount = 0;
            List<int> multihitDamageList = new List<int>();
            if ((mask & 0x20) != 0)
            {
                extraHitsCount = (int)reader.ReadVarInt();
                for (int i = 0; i < extraHitsCount; i++)
                {
                    multihitDamageList.Add((int)reader.ReadVarInt());
                }
            }

            var data = new DamagePacketData
            {
                TargetId = (int)targetId,
                ActorId = (int)actorId,
                SkillCode = (int)skillCode,
                SkillActionUid = skillActionUid,
                DamageType = damageType,
                Damage = damage,
                IsCritical = damageType == CriticalDamageType,
                IsBackAttack = specialFlags.IsBackAttack,
                IsFrontAttack = specialFlags.IsFrontAttack,
                IsParry = specialFlags.IsParry,
                IsPerfect = specialFlags.IsPerfect,
                IsDoubleDamage = specialFlags.IsDoubleDamage,
                AttackSpeed = (int)rawAttackSpeed,
                MultihitCount = extraHitsCount,
                MultihitDamageArray = multihitDamageList.ToArray()
            };

            return new ParsedDamagePacket(data, PacketProcessResult.SUCCES);

        }

        private SpecialFlags ReadSpecialBytesBlock(PacketReader reader, int mask)
        {
            SpecialFlags flags = new SpecialFlags();
            if ((mask & 0x02) != 0)
            {
                flags.IsParry = reader.ReadBit();
                flags.IsParry = reader.ReadBit();
                flags.IsPerfect = reader.ReadBit();
                flags.IsDoubleDamage = reader.ReadBit();
                reader.ReadBit();
                reader.ReadBit(); //isRestoration
                reader.ReadVarInt(); // RestorationHp
                reader.ReadBit();
                var attackAngle = reader.ReadU8();
                flags.IsBackAttack = (attackAngle & 0x01) != 0;
                flags.IsFrontAttack = (attackAngle & 0x02) != 0;
            }

            reader.ReadU32(); // unknown
            reader.ReadU32(); //unknown tail bytes
            return flags;
        }


        private static ParsedDamagePacket Fail(PacketProcessResult result) => new(null, result);
        private record ParsedDamagePacket(DamagePacketData? Data, PacketProcessResult Result)
        {
            public bool IsValid => Result == PacketProcessResult.SUCCES;
        }

        private struct SpecialFlags
        {
            public bool IsBackAttack { get; set; }
            public bool IsFrontAttack { get; set; }
            public bool IsParry { get; set; }
            public bool IsPerfect { get; set; }
            public bool IsDoubleDamage { get; set; }
        }

    }
}
