using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Friday.Core;
using Friday.Desktop;

namespace Friday.UnitTests;

/// <summary>
/// Arayüz testleri için tek bir STA iş parçacığı. Friday'in kendi kaynaklarını (renkler, yazı ölçeği, kontroller) yükler;
/// görünümler pencere açılmadan bellekte ölçülür, ekrana hiçbir şey çizilmez. WPF'te süreç başına tek Application
/// olabildiği için bütün arayüz testleri bu tek iş parçacığını paylaşır.
/// </summary>
internal static class UiHost
{
    private static readonly Lazy<Dispatcher> Ui = new(Start, LazyThreadSafetyMode.ExecutionAndPublication);

    public static T Run<T>(Func<T> work) => Ui.Value.Invoke(work);

    public static void Run(Action work) => Ui.Value.Invoke(work);

    /// <summary>Görünümü verilen boyda yerleştirir; bağlamalar, şablonlar ve Loaded işleri uygulanmış olur.</summary>
    public static void Layout(FrameworkElement element, double width = 1020, double height = 660)
    {
        element.Width = width;
        element.Height = height;
        var size = new Size(width, height);
        element.Measure(size);
        element.Arrange(new Rect(size));
        element.UpdateLayout();
        element.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
        element.UpdateLayout();
    }

    /// <summary>Görsel ağaçta, verilen koşula uyan ilk öğe.</summary>
    public static T? Find<T>(DependencyObject root, Func<T, bool>? match = null) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T found && (match is null || match(found)))
            {
                return found;
            }

            if (Find(child, match) is { } deeper)
            {
                return deeper;
            }
        }

        return null;
    }

    /// <summary>Görsel ağaçta koşula uyan bütün öğeler, sırasıyla.</summary>
    public static List<T> FindAll<T>(DependencyObject root, Func<T, bool>? match = null) where T : DependencyObject
    {
        var found = new List<T>();
        Collect(root, match, found);
        return found;
    }

    private static void Collect<T>(DependencyObject root, Func<T, bool>? match, List<T> found) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T item && (match is null || match(item)))
            {
                found.Add(item);
            }

            Collect(child, match, found);
        }
    }

    private static Dispatcher Start()
    {
        var ready = new TaskCompletionSource<Dispatcher>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.InitializeComponent();
                Theme.Apply(app.Resources, new FridaySettings { Theme = "koyu" });
                PageMotion.Enabled = false;
                ready.SetResult(Dispatcher.CurrentDispatcher);
            }
            catch (Exception exception)
            {
                ready.SetException(exception);
                return;
            }

            Dispatcher.Run();
        })
        {
            IsBackground = true,
            Name = "Friday arayüz testleri"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.GetAwaiter().GetResult();
    }
}
