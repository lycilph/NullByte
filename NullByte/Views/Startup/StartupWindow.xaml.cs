using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace NullByte.Views.Startup;

public partial class StartupWindow : Window
{
    private const string BinaryCharacters = "010101101001011010010101";
    private readonly Random random = new();

    public StartupWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        for (var index = 0; index < 24; index++)
        {
            var column = new TextBlock
            {
                Text = string.Join(Environment.NewLine, Enumerable.Range(0, 28).Select(_ => BinaryCharacters[random.Next(BinaryCharacters.Length)])),
                FontFamily = new FontFamily("Consolas"),
                FontSize = random.Next(11, 17),
                LineHeight = 19,
                Opacity = random.NextDouble() * 0.35 + 0.12,
                IsHitTestVisible = false
            };
            column.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");

            var transform = new TranslateTransform();
            column.RenderTransform = transform;
            Canvas.SetLeft(column, index * 39 + random.Next(-12, 12));
            RainCanvas.Children.Add(column);

            var animation = new DoubleAnimation
            {
                From = random.Next(-900, -300),
                To = 620,
                Duration = TimeSpan.FromSeconds(random.Next(7, 15)),
                RepeatBehavior = RepeatBehavior.Forever
            };

            animation.BeginTime = TimeSpan.FromSeconds(random.NextDouble() * 8);
            transform.BeginAnimation(TranslateTransform.YProperty, animation);
        }
    }
}
