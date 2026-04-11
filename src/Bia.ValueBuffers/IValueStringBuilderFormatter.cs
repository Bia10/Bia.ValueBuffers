namespace Bia.ValueBuffers;

/// <summary>
/// Provides a reusable, allocation-free formatting strategy for appending values to a
/// <see cref="ValueStringBuilder"/>.
/// </summary>
/// <typeparam name="T">The value type the formatter can append.</typeparam>
public interface IValueStringBuilderFormatter<T>
{
    /// <summary>
    /// Appends <paramref name="value"/> to <paramref name="builder"/>.
    /// </summary>
    /// <param name="builder">The destination builder.</param>
    /// <param name="value">The value to append.</param>
    void Append(ref ValueStringBuilder builder, T value);
}
