using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Friday.Core;

namespace Friday.Desktop;

/// <summary>
/// Friday'in sohbet cevabı biçimli gösterilir: "**kalın**" kalın, "*   madde" "• madde" (ayrıştırma <see cref="ChatMarkup"/>).
/// XAML'de: <c>local:ChatText.Markup="{Binding Text}"</c>. Yazı akarken her güncellemede yeniden kurulur.
/// </summary>
internal static class ChatText
{
    public static readonly DependencyProperty MarkupProperty =
        DependencyProperty.RegisterAttached("Markup", typeof(string), typeof(ChatText), new PropertyMetadata("", OnMarkupChanged));

    public static string GetMarkup(DependencyObject element) => (string)element.GetValue(MarkupProperty);

    public static void SetMarkup(DependencyObject element, string value) => element.SetValue(MarkupProperty, value);

    private static void OnMarkupChanged(DependencyObject element, DependencyPropertyChangedEventArgs change)
    {
        if (element is not TextBlock block)
        {
            return;
        }

        block.Inlines.Clear();
        foreach (var span in ChatMarkup.Parse(change.NewValue as string ?? ""))
        {
            var pieces = span.Text.Split('\n');
            for (var index = 0; index < pieces.Length; index++)
            {
                if (index > 0)
                {
                    block.Inlines.Add(new LineBreak());
                }

                if (pieces[index].Length > 0)
                {
                    block.Inlines.Add(span.Bold ? new Run(pieces[index]) { FontWeight = FontWeights.SemiBold } : new Run(pieces[index]));
                }
            }
        }
    }
}
