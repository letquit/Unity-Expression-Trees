using System;
using System.Linq.Expressions;
using UnityEngine;

/// <summary>
/// 【表达式树算术运算演示】
/// 
/// 核心能力：在运行时动态构建数学计算公式并编译为高性能委托
/// 
/// 等价于生成如下 C# 代码：
///   (int baseDamage, int multiplier) => baseDamage * multiplier
/// 
/// 与前两课的本质区别：
/// - 属性/方法调用：需要反射获取 MemberInfo/MethodInfo → AOT 风险
/// - 算术运算：纯表达式树节点，零反射 → ✅ AOT 安全
/// 
/// Unity 实战应用场景：
/// - 数据驱动伤害公式：从 ScriptableObject/JSON 加载 "(base * mult) - defense"
/// - 可视化脚本数学节点：将节点图编译为单个委托而非逐节点解释执行
/// - Modding 数值系统：允许 Mod 作者自定义计算公式字符串
/// - 热更新平衡性调整：无需重新编译即可修改战斗数值
/// </summary>
public class DamageCalculator : MonoBehaviour
{
    private void Start()
    {
        // 编译伤害计算委托（应在初始化阶段完成，结果缓存复用）
        var damageExpression = CreateDamageEvaluator();
        
        // 调用性能等同于手写的 (a, b) => a * b
        var damage = damageExpression(10, 2);
        
        Debug.Log($"Calculated Damage: {damage}"); // 输出: Calculated Damage: 20
    }

    /// <summary>
    /// 【核心工厂方法】构建乘法伤害公式
    /// 
    /// 表达式树算术 API 速查：
    /// - Expression.Add(a, b)       → a + b
    /// - Expression.Subtract(a, b)  → a - b
    /// - Expression.Multiply(a, b)  → a * b
    /// - Expression.Divide(a, b)    → a / b  ⚠️ 整数除法，无除零保护
    /// - Expression.Modulo(a, b)    → a % b
    /// - Expression.Negate(a)       → -a
    /// - Expression.Condition(...)  → ternary ? :
    /// 
    /// ⚠️ 注意：这些运算符不会自动处理溢出/除零
    /// 生产级实现必须手动插入边界检查节点
    /// </summary>
    public Func<int, int, int> CreateDamageEvaluator()
    {
        // Step 1: 声明公式的输入参数
        // 每个 ParameterExpression 在树中代表一个独立的变量绑定
        var baseDamage = Expression.Parameter(typeof(int), "baseDamage");
        var multiplier = Expression.Parameter(typeof(int), "multiplier");

        // Step 2: 构建运算体
        // Expression.Multiply 创建一个 BinaryExpression 节点
        // 它不执行任何计算，仅记录"这两个节点之间是乘法关系"
        var body = Expression.Multiply(baseDamage, multiplier);

        // Step 3: 封装为 Lambda 并编译
        // Func<int, int, int> 的参数顺序必须与下方参数数组顺序严格一致
        return Expression.Lambda<Func<int, int, int>>(body, baseDamage, multiplier).Compile();
    }
}