using QuestPDF.Infrastructure;

namespace Coldwire.QuestPDF.Html.Rendering;

/// <summary>
/// Pile de styles scopée : un <see cref="Scope"/> dépile à sa libération, donc un style ne survit
/// pas à la récursion qui l'a empilé.
/// </summary>
internal sealed class StyleStack
{
    private readonly Stack<TextStyle> _styles = new();

    public StyleStack(TextStyle root) => _styles.Push(root);

    public TextStyle Current => _styles.Peek();

    /// <summary>Nombre de styles empilés au-dessus de la racine.</summary>
    public int Depth => _styles.Count - 1;

    public Scope Push(Func<TextStyle, TextStyle> apply)
    {
        _styles.Push(apply(Current));
        return new Scope(this);
    }

    public readonly struct Scope : IDisposable
    {
        private readonly StyleStack _owner;

        internal Scope(StyleStack owner) => _owner = owner;

        public void Dispose() => _owner._styles.Pop();
    }
}
