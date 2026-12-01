using UnityEngine;

namespace RpgCore
{
    /// <summary>
    /// 敌人 AI：发现玩家 → 靠近 → 进入攻击距离后挥砍 → 玩家死了就站住。
    /// 不依赖 NavMesh，拖进任意场景就能跑。
    /// </summary>
    [AddComponentMenu("RPG Core/Rpg Enemy AI")]
    [RequireComponent(typeof(RpgCharacter))]
    [DisallowMultipleComponent]
    public class RpgEnemyAI : MonoBehaviour
    {
        [Header("感知")]
        public float detectRange = 14f;
        public float loseRange = 20f;
        public float attackRange = 1.5f;
        public float attackCooldown = 1.5f;

        [Header("待机")]
        public float idleTurnInterval = 3f;

        RpgCharacter self;
        RpgCharacter target;
        float nextAttackTime;
        float nextIdleTurn;
        Vector3 home;
        float wanderYaw;

        public RpgCharacter Target { get { return target; } }

        void Awake()
        {
            self = GetComponent<RpgCharacter>();
            self.team = 1;
            home = transform.position;
            wanderYaw = transform.eulerAngles.y;
        }

        void Start()
        {
            attackRange = Mathf.Max(attackRange, self.Height * 0.85f);
        }

        void Update()
        {
            if (!self.IsAlive) return;

            if (target == null || !target.IsAlive) target = FindTarget();

            if (target == null)
            {
                IdleWander();
                return;
            }

            Vector3 to = target.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;

            if (dist > loseRange)
            {
                target = null;
                return;
            }

            if (dist > attackRange)
            {
                self.SetMove(to.normalized, dist > 4.5f);
            }
            else
            {
                self.SetMove(Vector3.zero, false);
                self.FaceTowards(target.transform.position);

                if (Time.time >= nextAttackTime && !self.IsBusy)
                {
                    nextAttackTime = Time.time + attackCooldown;
                    self.Attack();
                }
            }
        }

        void IdleWander()
        {
            if (Time.time < nextIdleTurn) return;
            nextIdleTurn = Time.time + idleTurnInterval;

            Vector3 offset = home - transform.position;
            offset.y = 0f;

            if (offset.magnitude > 1.5f)
            {
                self.SetMove(offset.normalized, false);
            }
            else
            {
                wanderYaw += Random.Range(-60f, 60f);
                transform.rotation = Quaternion.Euler(0f, wanderYaw, 0f);
            }
        }

        RpgCharacter FindTarget()
        {
            RpgPlayerInput p = FindObjectOfType<RpgPlayerInput>();
            if (p == null) return null;

            RpgCharacter c = p.GetComponent<RpgCharacter>();
            if (c == null || !c.IsAlive) return null;

            if (Vector3.Distance(transform.position, c.transform.position) > detectRange) return null;
            return c;
        }
    }
}
