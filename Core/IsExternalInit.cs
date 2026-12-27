#if NETSTANDARD2_1
// Compiler marker for init-only properties and records on .NET Standard.
namespace System.Runtime.CompilerServices;
internal static class IsExternalInit { }
#endif
