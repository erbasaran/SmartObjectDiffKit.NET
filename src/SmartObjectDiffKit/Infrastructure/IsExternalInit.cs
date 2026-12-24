#if !NET
namespace System.Runtime.CompilerServices;

/// <summary>
/// Lets the compiler emit init-only members, which records use, for .NET Standard 2.0.
/// </summary>
internal static class IsExternalInit;
#endif
