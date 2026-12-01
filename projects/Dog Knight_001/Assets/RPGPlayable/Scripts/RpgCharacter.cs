using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RpgCore
{
    /// <summary>可受伤对象。玩家、敌人、木桩都实现它。</summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        void TakeDamage(DamageInfo info);
    }

    public struct DamageInfo
    {
        public int Amount;
        public Vector3 Point;
        public Vector3 Direction;
        public GameObject Source;
    }

    /// <summary>
    /// 角色核心：移动、跳跃、转向、动画状态机驱动、生命与受击。
    /// 同时被玩家（RpgPlayerInput）和敌人（RpgEnemyAI）复用。
    ///
    /// 设计前提：素材自带的 DogControl.controller 没有任何 Animator 参数，
    /// 所以全部动画都用 CrossFadeInFixedTime 按状态名切换，不依赖参数。
    /// </summary>
    [AddComponentMenu("RPG Core/Rpg Character")]
    [DisallowMultipleComponent]
    public class RpgCharacter : MonoBehaviour, IDamageable
    {
        public const string AnimIdle = "Idle_Battle";
        public const string AnimWalk = "WalkForwardBattle";
        public const string AnimRun = "RunForwardBattle";
        public const string AnimAttack1 = "Attack01";
        public const string AnimAttack2 = "Attack02";
        public const string AnimDefend = "Defend";
        public const string AnimHit = "GetHit";
        public const string AnimDizzy = "Dizzy";
        public const string AnimDie = "Die";
        public const string AnimRevive = "DieRecover";

        [Header("移动")]
        public float walkSpeed = 2.2f;
        public float runSpeed = 4.6f;
        public float acceleration = 22f;
        public float turnSpeed = 720f;

        [Header("跳跃与重力")]
        public float jumpHeight = 1.1f;
        public float gravity = -22f;

        [Header("战斗")]
        public int team = 0;
        public int maxHealth = 100;
        public int attackDamage = 18;
        public float attackCooldown = 0.22f;
        public float attackReach = 1.1f;
        public float attackRadius = 0.85f;

        [Header("表现")]
        public float hitLockSeconds = 0.45f;
        public float deathDestroyDelay = 3f;
        public bool autoFixMaterials = true;

        public event Action<RpgCharacter> OnHealthChanged;
        public event Action<RpgCharacter> OnDied;

        CharacterController cc;
        Animator anim;

        int health;
        bool alive = true;
        bool defending;
        float verticalVelocity;
        float currentSpeed;
        float actionUntil;
        float nextAttackTime;
        int comboIndex;
        Vector3 moveDir;
        bool sprintWanted;
        bool controllerFitted;

        public bool IsAlive { get { return alive; } }
        public bool IsBusy { get { return Time.time < actionUntil; } }
        public bool IsDefending { get { return defending; } }
        public int Health { get { return health; } }
        public int MaxHealth { get { return maxHealth; } }
        public float CurrentSpeed { get { return currentSpeed; } }
        public Vector3 MoveIntent { get { return moveDir; } }
        public CharacterController Controller { get { return cc; } }
        public Animator Animator2 { get { return anim; } }
        public float Height { get { return cc != null ? cc.height : 1.6f; } }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            if (cc == null)
            {
                cc = gameObject.AddComponent<CharacterController>();
                FitController(cc);
                controllerFitted = true;
            }

            anim = GetComponentInChildren<Animator>();
            if (anim != null && anim.applyRootMotion) anim.applyRootMotion = false;

            health = maxHealth;
            attackReach = Mathf.Max(attackReach, Height * 0.55f);
            attackRadius = Mathf.Max(attackRadius, Height * 0.35f);
        }

        void Start()
        {
            if (autoFixMaterials) RpgMaterialFixer.FixHierarchy(gameObject);

            if (anim == null)
                Debug.LogWarning("[RpgCore] " + name + " 找不到 Animator，动作不会播放。", this);
            else if (anim.runtimeAnimatorController == null)
                Debug.LogWarning("[RpgCore] " + name + " 的 Animator 没指定 Controller。", this);

            PlayIdle();
        }

        /// <summary>按模型实际包围盒自动设置胶囊体，换任意模型都不用调参数。</summary>
        void FitController(CharacterController c)
        {
            Renderer[] rs = GetComponentsInChildren<Renderer>();
            if (rs.Length == 0)
            {
                c.height = 1.8f; c.radius = 0.4f; c.center = new Vector3(0f, 0.9f, 0f);
            }
            else
            {
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

                float h = Mathf.Max(0.5f, b.size.y);
                c.height = h * 0.95f;
                c.radius = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z) * 0.28f, 0.15f, c.height * 0.45f);
                c.center = new Vector3(0f, b.center.y - transform.position.y, 0f);
            }

            c.stepOffset = Mathf.Min(0.35f, c.height * 0.3f);
            c.slopeLimit = 50f;
            c.skinWidth = Mathf.Max(0.01f, c.radius * 0.1f);
        }

        // ---------------------------------------------------------------- 外部指令

        /// <summary>每帧设置移动意图。worldDir 为世界空间方向，长度 0~1。</summary>
        public void SetMove(Vector3 worldDir, bool sprint)
        {
            worldDir.y = 0f;
            moveDir = worldDir.sqrMagnitude > 1f ? worldDir.normalized : worldDir;
            sprintWanted = sprint;
        }

        public void SetDefend(bool on)
        {
            if (!alive) return;
            if (defending == on) return;
            defending = on;
            if (on)
            {
                anim.CrossFadeInFixedTime(AnimDefend, 0.12f, 0);
            }
            else
            {
                actionUntil = 0f;
                PlayIdle();
            }
        }

        public void Jump()
        {
            if (!alive || cc == null || !cc.isGrounded) return;
            verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(gravity) * Mathf.Max(0.1f, jumpHeight));
        }

        public void FaceTowards(Vector3 worldPoint)
        {
            Vector3 to = worldPoint - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(to), turnSpeed * Time.deltaTime * 3f);
        }

        // ---------------------------------------------------------------- 主循环

        void Update()
        {
            if (cc == null) return;

            if (!alive)
            {
                ApplyGravityOnly();
                return;
            }

            float targetSpeed = 0f;
            if (!IsBusy && !defending && moveDir.sqrMagnitude > 0.01f)
                targetSpeed = sprintWanted ? runSpeed : walkSpeed;
            else if (defending && moveDir.sqrMagnitude > 0.01f)
                targetSpeed = walkSpeed * 0.45f;

            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, acceleration * Time.deltaTime);

            if (moveDir.sqrMagnitude > 0.01f && currentSpeed > 0.05f && !IsBusy)
            {
                Quaternion want = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * Time.deltaTime);
            }

            Vector3 velocity = moveDir * currentSpeed * Time.deltaTime;

            if (cc.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            verticalVelocity += gravity * Time.deltaTime;
            velocity.y = verticalVelocity * Time.deltaTime;

            cc.Move(velocity);

            UpdateLocomotionAnim();
        }

        void ApplyGravityOnly()
        {
            verticalVelocity += gravity * Time.deltaTime;
            cc.Move(new Vector3(0f, verticalVelocity * Time.deltaTime, 0f));
        }

        void UpdateLocomotionAnim()
        {
            if (anim == null || defending || IsBusy) return;
            if (anim.runtimeAnimatorController == null) return;

            string want;
            if (currentSpeed < 0.15f) want = AnimIdle;
            else if (currentSpeed > walkSpeed + 0.35f) want = AnimRun;
            else want = AnimWalk;

            AnimatorStateInfo st = anim.GetCurrentAnimatorStateInfo(0);
            if (st.IsName(want) && !anim.IsInTransition(0)) return;

            anim.CrossFadeInFixedTime(want, 0.15f, 0);
        }

        void PlayIdle()
        {
            if (anim == null || anim.runtimeAnimatorController == null) return;
            anim.CrossFadeInFixedTime(AnimIdle, 0.2f, 0);
        }

        // ---------------------------------------------------------------- 攻击

        /// <summary>请求一次攻击。连点会自动 Attack01 → Attack02 交替。</summary>
        public void Attack()
        {
            if (!alive || defending) return;
            if (Time.time < nextAttackTime) return;
            if (IsBusy && Time.time < actionUntil - 0.3f) return;

            comboIndex = comboIndex == 1 ? 2 : 1;
            string state = comboIndex == 1 ? AnimAttack1 : AnimAttack2;

            PlayAction(state, -1f, 0.06f);
            nextAttackTime = Time.time + attackCooldown;

            if (isActiveAndEnabled) StartCoroutine(HitWindow(ClipLength(state) * 0.4f));
        }

        IEnumerator HitWindow(float delay)
        {
            yield return new WaitForSeconds(Mathf.Max(0.05f, delay));
            if (!alive) yield break;

            Vector3 center = transform.position
                             + Vector3.up * (cc != null ? cc.height * 0.55f : 0.9f)
                             + transform.forward * attackReach * 0.55f;

            Collider[] hits = Physics.OverlapSphere(center, attackRadius, ~0, QueryTriggerInteraction.Ignore);
            HashSet<RpgCharacter> done = new HashSet<RpgCharacter>();

            for (int i = 0; i < hits.Length; i++)
            {
                RpgCharacter other = hits[i].GetComponentInParent<RpgCharacter>();
                if (other == null || other == this) continue;
                if (!other.IsAlive || other.team == team) continue;
                if (!done.Add(other)) continue;

                other.TakeDamage(new DamageInfo
                {
                    Amount = attackDamage,
                    Point = hits[i].ClosestPoint(center),
                    Direction = transform.forward,
                    Source = gameObject
                });
            }
        }

        // ---------------------------------------------------------------- 受伤与死亡

        /// <summary>
        /// 素材的 Attack 片段里自带一个名为 "Hit" 的动画事件，找不到接收者时会刷警告。
        /// 这里提供空实现来接收它；伤害判定仍由 HitWindow 协程负责，避免依赖事件是否命中。
        /// </summary>
        public void Hit()
        {
        }

        public void TakeDamage(DamageInfo info)
        {
            if (!alive) return;

            int amount = Mathf.Max(1, defending ? info.Amount / 2 : info.Amount);
            health = Mathf.Max(0, health - amount);

            if (OnHealthChanged != null) OnHealthChanged(this);
            Debug.Log("[RpgCore] " + name + " 受到 " + amount + " 伤害，剩余 " + health);

            if (health <= 0)
            {
                Die();
                return;
            }

            if (!defending) PlayAction(AnimHit, hitLockSeconds, 0.06f);
        }

        void Die()
        {
            alive = false;
            defending = false;
            currentSpeed = 0f;
            actionUntil = float.MaxValue;

            PlayAction(AnimDie, 2f, 0.1f);
            if (OnDied != null) OnDied(this);

            if (deathDestroyDelay > 0f && team != 0)
                Destroy(gameObject, deathDestroyDelay);
        }

        /// <summary>玩家复活：血量回满、播放起身动作。</summary>
        public void Revive()
        {
            health = maxHealth;
            alive = true;
            actionUntil = 0f;
            verticalVelocity = 0f;
            PlayAction(AnimRevive, ClipLength(AnimRevive) * 0.9f, 0.1f);
            if (OnHealthChanged != null) OnHealthChanged(this);
        }

        public void Heal(int amount)
        {
            if (!alive) return;
            health = Mathf.Min(maxHealth, health + Mathf.Max(0, amount));
            if (OnHealthChanged != null) OnHealthChanged(this);
        }

        // ---------------------------------------------------------------- 动画工具

        public void PlayAction(string state, float lockSeconds, float fade)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return;
            anim.CrossFadeInFixedTime(state, Mathf.Max(0.01f, fade), 0);

            if (lockSeconds < 0f) lockSeconds = Mathf.Max(0.15f, ClipLength(state) * 0.9f);
            actionUntil = Mathf.Max(actionUntil, Time.time + lockSeconds);
        }

        /// <summary>取片段长度。clip 名可能带模型前缀，所以用后缀匹配。</summary>
        public float ClipLength(string state)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return 0.6f;
            AnimationClip[] clips = anim.runtimeAnimatorController.animationClips;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] == null) continue;
                if (clips[i].name == state || clips[i].name.EndsWith(state, StringComparison.Ordinal))
                    return clips[i].length;
            }
            return 0.6f;
        }
    }
}
