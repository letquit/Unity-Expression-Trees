using UnityEngine;

/// <summary>
/// 【Enemy 行为组件】表达式树状态机的方法调用目标
/// 
/// 在 EnemyStateMachine 中的角色：
///   typeof(Enemy).GetMethod("Attack", new[] { typeof(Hero) })
///     → Expression.Call(enemyParam, methodInfo, heroParam)
///     → Compile() → Action<Enemy, Hero> 委托
/// 
/// ⚠️ AOT / IL2CPP 关键警告：
/// 与 Hero 类的属性一样，这三个方法通过字符串名反射获取。
/// IL2CPP 无法追踪表达式树中的字符串引用，必须添加 [Preserve]
/// 或 link.xml 保留，否则 AOT 构建后 GetMethod 返回 null，
/// CreateActionExpression 将抛出 ArgumentException。
/// </summary>
public class Enemy : MonoBehaviour
{
    /// <summary>
    /// 攻击性等级 — 用于调试/可视化状态机行为累积效果
    /// Attack +10, Taunt +5, Patrol 重置为 0
    /// 
    /// 💡 注意：此属性未被状态机读取，仅作为行为副作用存在
    /// 如果未来需要基于 AggressionLevel 做二级决策，
    /// 需在 EnemyStateMachine 中添加对应的 Expression.Property 节点
    /// </summary>
    public int AggressionLevel { get; set; } = 0;

    /// <summary>
    /// 攻击行为 — 对应状态机条件: hero.Health < 30
    /// 
    /// ⚠️ 签名契约：必须严格匹配 void Method(Hero)
    /// EnemyStateMachine.CreateActionExpression 硬编码了：
    ///   - 返回类型: void (Action<Enemy, Hero> 隐含)
    ///   - 参数类型: new[] { typeof(Hero) }
    ///   - 实例绑定: 第一个参数隐式为 Enemy 实例 (Call 的第一个参数)
    /// 
    /// 任何签名变更（如改为 static、增加参数、改返回类型）
    /// 都不会产生编译错误，仅在运行时 GetMethod 失败
    /// </summary>
    [UnityEngine.Scripting.Preserve] // 🔑 AOT 安全：防止 IL2CPP 裁剪
    public void Attack(Hero hero)
    {
        AggressionLevel += 10;
        Debug.Log("Enemy attacks the hero!");
        
        // 💡 生产扩展点：此处可接入动画/音效/伤害系统
        // animator.SetTrigger("Attack");
        // hero.TakeDamage(calculateDamage());
    }

    /// <summary>
    /// 嘲讽行为 — 对应状态机条件: hero.Distance < 10f && hero.Health >= 30
    /// </summary>
    [UnityEngine.Scripting.Preserve]
    public void Taunt(Hero hero)
    {
        AggressionLevel += 5;
        Debug.Log("Enemy taunts the hero!");
    }

    /// <summary>
    /// 巡逻行为 — 默认回退状态（所有条件均不满足时触发）
    /// 
    /// 💡 设计模式：Patrol 作为嵌套 Condition 的最内层 else 分支
    /// 这意味着它是"兜底行为"，确保状态机在任何状态下都有输出
    /// 永远不要让状态机存在无分支的条件路径
    /// </summary>
    [UnityEngine.Scripting.Preserve]
    public void Patrol(Hero hero)
    {
        AggressionLevel = 0;
        Debug.Log("Enemy is patrolling.");
    }
}