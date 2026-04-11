namespace Bia.ValueBuffers;

/// <summary>
/// Delegate used by the delegate-based append-join overloads on <see cref="ValueStringBuilder"/>.
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
/// <param name="builder">The builder to append to (passed by reference).</param>
/// <param name="item">The element to append.</param>
public delegate void AppendElement<T>(ref ValueStringBuilder builder, T item);
