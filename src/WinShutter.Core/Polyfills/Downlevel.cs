// net48 那一档缺、而源码已经在用的 BCL 成员，全部补在这一个文件里；net10 编译时整个文件不参与。
//
// 规矩只有一条：**只补与 BCL 同名同语义的东西**。本工具自己的便利函数混进来，将来 TFM 收敛时就删不掉了。
// 另一个不能混的东西是"本可以靠改调用点消掉"的差距——那类直接在调用点写成两档都有的写法
// （例：字符串截断一律 Substring，不用 [..8] / [..^4]，因为 Index/Range 在 4.8 上要么补两个类型要么补扩展方法，
// 补出来比那五行调用更重）。
#if NET48

// record 与 init 访问器要这个哨兵类型：编译器按名字找它，运行时谁也不读它的内容。
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}

namespace System
{
    internal static class DownlevelStringExtensions
    {
        /// <summary>net48 的 BCL 只有 <c>Contains(string)</c>，带 <see cref="StringComparison"/> 的重载是
        /// netcoreapp2.1 才加的。语义与 BCL 那份逐字一致（找不到返回 false，空串返回 true），
        /// 所以调用点不需要知道自己在哪一档。</summary>
        public static bool Contains(this string source, string value, StringComparison comparison) =>
            source.IndexOf(value, comparison) >= 0;
    }

    /// <summary>4.8 的 <c>Dictionary</c> 与 <c>KeyValuePair</c> 上没有这几位（都在 netstandard2.1 才进 BCL）。
    /// 签名与返回类型都照 netcore 那份抄：单参那个在找不到时给 <c>default</c>，所以返回类型不带 <c>?</c>——
    /// 写成 <c>TValue?</c> 会让 <c>int i = d.GetValueOrDefault(k)</c> 这一发在 4.8 上变成可空赋值告警，
    /// 两前端的输出就更不一样了。</summary>
    internal static class DownlevelDictionaryExtensions
    {
        public static TValue GetValueOrDefault<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> dictionary, TKey key)
            => dictionary.TryGetValue(key, out TValue v) ? v : default!;

        public static TValue GetValueOrDefault<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> dictionary, TKey key, TValue defaultValue)
            => dictionary.TryGetValue(key, out TValue v) ? v : defaultValue;

        public static void Deconstruct<TKey, TValue>(this KeyValuePair<TKey, TValue> pair, out TKey key, out TValue value)
        {
            key = pair.Key;
            value = pair.Value;
        }
    }
}

#endif
