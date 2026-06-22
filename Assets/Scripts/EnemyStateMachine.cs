using System;
using System.Linq.Expressions;
using UnityEngine;

/// <summary>
/// 【表达式树完整实战：动态敌人状态机】
/// 
/// 架构亮点：双层编译策略
/// - 外层 Lambda (stateEvaluator): 根据 Enemy/Hero 状态 → 返回一个 Action 委托
/// - 内层 Lambda (attack/taunt/patrol): 预编译的行为方法包装器
/// - Condition 节点通过 Constant 嵌入内层委托 → 决策与执行均无运行时开销
/// 
/// ⚠️ 严重性能警告：
/// 当前 Update() 中每帧调用 stateEvaluator 是正确的（它是编译后的委托），
/// 但 behavior = stateEvaluator(...) 每帧产生一次委托赋值。
/// 生产环境应增加脏检查：仅在状态变化时重新求值。
/// </summary>
public class EnemyStateMachine : MonoBehaviour
{
    /// <summary>
    /// 状态评估器：输入 (Enemy, Hero) → 输出当前应执行的 Action<Enemy, Hero>
    /// 注意返回值类型是委托本身，而非枚举/string/int
    /// </summary>
    private Func<Enemy, Hero, Action<Enemy, Hero>> stateEvaluator;
    
    private Action<Enemy, Hero> behavior;
    private Hero hero;
    private Enemy enemy;
    
    private void Start()
    {
        hero = FindAnyObjectByType<Hero>();
        enemy = FindAnyObjectByType<Enemy>();
        
        // 🔑 仅在初始化时编译一次，后续每帧调用都是原生 IL 执行
        stateEvaluator = CreateDynamicStateMachine();
    }

    private void Update()
    {
        // ✅ stateEvaluator 是编译后的委托，调用性能等同于手写 switch-case
        // ⚠️ 优化建议：缓存上一帧的 behavior，仅当引用变化时才重新赋值
        behavior = stateEvaluator(enemy, hero);
        
        // 执行当前帧选中的行为
        behavior(enemy, hero);
        
        Debug.Log($"Enemy Aggression Level: {enemy.AggressionLevel}");
    }

    /// <summary>
    /// 【核心】构建完整的动态状态机表达式树
    /// 
    /// 生成的等价 C# 代码：
    /// (Enemy enemy, Hero hero) =>
    ///     hero.Health < 30 ? attackAction 
    ///     : hero.Distance < 10f ? tauntAction 
    ///     : patrolAction
    /// 
    /// 其中 attackAction/tauntAction/patrolAction 是预编译的常量委托
    /// </summary>
    public Func<Enemy, Hero, Action<Enemy, Hero>> CreateDynamicStateMachine()
    {
        // === Step 1: 声明外层 Lambda 参数 ===
        var enemyParam = Expression.Parameter(typeof(Enemy), "enemy");
        var heroParam = Expression.Parameter(typeof(Hero), "hero");

        // === Step 2: 构建状态条件（组合第1课属性访问 + 第4课比较运算）===
        
        // 条件A: hero.Health < 30
        // ⚠️ Expression.Property 依赖反射获取 PropertyInfo → AOT 平台需注意
        var heroLowHealth = Expression.LessThan(
            Expression.Property(heroParam, "Health"),
            Expression.Constant(30)
        );

        // 条件B: hero.Distance < 10f
        var heroNear = Expression.LessThan(
            Expression.Property(heroParam, "Distance"),
            Expression.Constant(10f)
        );
        
        // 💡 调试提示：此处打印的是表达式树的 ToString()，不是运行时布尔值！
        // 输出类似: "(hero.Health < 30)" — 这仅用于验证树结构是否正确
        Debug.Log($"HeroLowHealth:{heroLowHealth}");
        Debug.Log($"HeroNear:{heroNear}");

        // === Step 3: 预编译行为委托（第2课方法调用的应用）===
        // 🔑 关键设计：行为在状态机编译前就已独立编译完成
        // 它们作为 Constant 嵌入条件分支，避免了每次状态切换时重复 Compile
        var attack = CreateActionExpression("Attack").Compile();
        var taunt = CreateActionExpression("Taunt").Compile();
        var patrol = CreateActionExpression("Patrol").Compile();

        // === Step 4: 构建嵌套条件分支（第4课 Condition 的高级用法）===
        
        // 内层: hero.Distance < 10f ? taunt : patrol
        // ⚠️ Expression.Constant(taunt) 将已编译的委托作为常量嵌入表达式树
        // 这是"委托作为一等公民"在表达式树中的体现
        var tauntOrPatrol = Expression.Condition(
            heroNear, 
            Expression.Constant(taunt),   // Type: Action<Enemy, Hero>
            Expression.Constant(patrol)   // Type: Action<Enemy, Hero> ← 类型必须一致
        );
        
        // 外层: hero.Health < 30 ? attack : (内层结果)
        // 嵌套 Condition 实现 else-if 链，等价于 switch-case
        var finalCondition = Expression.Condition(
            heroLowHealth, 
            Expression.Constant(attack),  // Type: Action<Enemy, Hero>
            tauntOrPatrol                 // Type: Action<Enemy, Hero> ← 与 attack 类型一致
        );

        // === Step 5: 封装并编译外层状态机 ===
        var lambda = Expression.Lambda<Func<Enemy, Hero, Action<Enemy, Hero>>>(
            finalCondition, enemyParam, heroParam
        );
        return lambda.Compile();
    }
    
    /// <summary>
    /// 【辅助工厂】构建单个行为的表达式树（未编译）
    /// 
    /// 返回 Expression 而非直接编译，允许调用方决定何时 Compile
    /// 在本例中由 CreateDynamicStateMachine 统一编译后作为 Constant 嵌入
    /// 
    /// ⚠️ GetMethod 使用了精确类型匹配 new[] { typeof(Hero) }
    /// 如果 Enemy 有多个同名重载方法，省略此参数会导致 AmbiguousMatchException
    /// </summary>
    private Expression<Action<Enemy, Hero>> CreateActionExpression(string methodName)
    {
        // ⚠️ 注意：这里的参数是新创建的独立实例
        // 它们与外层 Lambda 的参数无关，因为内层 Lambda 是独立编译的
        var enemyParam = Expression.Parameter(typeof(Enemy), "enemy");
        var heroParam = Expression.Parameter(typeof(Hero), "hero");

        // 通过反射获取方法元数据（AOT 风险点）
        var method = typeof(Enemy).GetMethod(methodName, new[] { typeof(Hero) })
            ?? throw new ArgumentException($"Method {methodName}(Hero) not found on Enemy");

        // 构建方法调用节点
        var call = Expression.Call(enemyParam, method, heroParam);
        
        return Expression.Lambda<Action<Enemy, Hero>>(call, enemyParam, heroParam);
    }
}