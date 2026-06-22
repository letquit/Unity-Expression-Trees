using System;
using System.Linq.Expressions;
using UnityEngine;

/// <summary>
/// 【表达式树方法调用演示】
/// 
/// 核心能力：通过字符串名称 + object 参数，在运行时构建并编译方法调用委托
/// 
/// 等价于生成如下 C# 代码：
///   (Player instance, object arg) => instance.TakeDamage((int)arg)
/// 
/// 与反射 MethodInfo.Invoke 的性能对比：
/// - MethodInfo.Invoke: ~500ns/次（装箱 + 参数数组分配 + 安全校验）
/// - 编译后的表达式树委托: ~2ns/次（仅首次 Compile 有开销）
/// - 性能差距约 250 倍，这在每帧执行数百次的游戏逻辑中至关重要
/// </summary>
public class MethodInvocationDemo : MonoBehaviour
{
    private void Start()
    {
        // 通过字符串创建方法调用器
        var action = CreateMethodInvoker<Player>("TakeDamage");
        var player = new Player();
        
        // ⚠️ 注意：第二个参数是 object 类型，内部会自动转换为 int
        // 如果传入类型不兼容（如 string），将在运行时抛出 InvalidCastException
        action(player, 25); // 输出: Took 25 damage!
    }

    /// <summary>
    /// 【核心工厂方法】动态构建带单参数的方法调用委托
    /// 
    /// 设计决策说明：
    /// - 返回 Action<T, object> 而非 Action<T, TArg>：
    ///   因为 methodName 来自外部数据（JSON/配置），调用方无法在编译期知道参数类型。
    ///   使用 object 作为统一入口，在表达式树内部完成类型转换。
    /// 
    /// ⚠️ 当前限制：仅支持恰好 1 个参数的方法
    /// 生产级实现需要支持 0~N 个参数，通常通过 params object[] 或重载实现
    /// </summary>
    public Action<T, object> CreateMethodInvoker<T>(string methodName)
    {
        // Step 1: 创建两个参数节点
        // instance → 方法调用的目标对象（this）
        // argument → 外部传入的参数，类型为 object（通用接口）
        var instance = Expression.Parameter(typeof(T), "instance");
        var argument = Expression.Parameter(typeof(object), "arg");

        // Step 2: 通过反射获取方法元数据
        // ⚠️ GetMethod(string) 只查找公共实例方法
        // 如需查找私有/静态/重载方法，需使用 GetMethod(name, BindingFlags, types) 重载
        var method = typeof(T).GetMethod(methodName) ??
                     throw new ArgumentException($"Method {methodName} not found on type {typeof(T).Name}");

        // Step 3: 🔑 关键步骤 — 构建类型转换节点
        // 外部传入的是 object，但 TakeDamage 期望 int
        // Expression.Convert 在表达式树中插入一个 unbox/cast 指令
        // 如果没有这一步，Compile() 会因类型不匹配而抛出 ArgumentException
        // ⚠️ 假设方法恰好有 1 个参数；多参数方法需遍历 method.GetParameters()
        var convertedArg = Expression.Convert(
            argument,
            method.GetParameters()[0].ParameterType
        );

        // Step 4: 构建方法调用表达式节点
        // Expression.Call(instance, method, args...) 等价于 instance.Method(args...)
        // 对于静态方法，第一个参数传 null
        var call = Expression.Call(instance, method, convertedArg);

        // Step 5: 组合为 Lambda 并编译
        // 参数顺序必须与 Lambda 泛型签名 Action<T, object> 一致
        return Expression.Lambda<Action<T, object>>(call, instance, argument).Compile();
    }
}