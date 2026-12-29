using NullByte.Presentation.Dialogs;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.Views.Dialogs;
using System.Windows.Controls;

namespace NullByte.Presentation.Tests.Views;

public sealed class NewGameDialogViewTests
{
    [Fact]
    public void Constructed_Dialog_HasModeCardsAndDefaultStartButton()
    {
        StaTestRunner.Run(() =>
        {
            var view = new NewGameDialogView
            {
                DataContext = new NewGameDialogViewModel("Start new game", "Warning message")
            };

            var tutorial = Assert.IsType<RadioButton>(view.FindName("TutorialOption"));
            var freeplay = Assert.IsType<RadioButton>(view.FindName("FreeplayOption"));
            var confirm = Assert.IsType<Button>(view.FindName("ConfirmButton"));
            var cancel = Assert.IsType<Button>(view.FindName("CancelButton"));

            Assert.Equal("NewGameMode", tutorial.GroupName);
            Assert.Equal("NewGameMode", freeplay.GroupName);
            Assert.True(confirm.IsDefault);
            Assert.NotNull(cancel);
        });
    }
}
