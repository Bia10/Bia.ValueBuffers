namespace Bia.ValueBuffers;

/// <summary>
/// Delegate used by
/// <see cref="ValueStringBuilder.AppendJoin{T}(char,System.Collections.Generic.IEnumerable{T},AppendElement{T})"/>.
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
/// <param name="builder">The builder to append to (passed by reference).</param>
/// <param name="item">The element to append.</param>
public delegate void AppendElement<T>(ref ValueStringBuilder builder, T item);
