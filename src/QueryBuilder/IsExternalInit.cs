#if NETFRAMEWORK
namespace System.Runtime.CompilerServices;

// Required by the compiler for positional records on .NET Framework.
#pragma warning disable S2094 // Compiler marker type.
internal static class IsExternalInit
{
}
#endif