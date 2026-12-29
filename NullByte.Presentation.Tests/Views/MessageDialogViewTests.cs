using NullByte.Presentation.Dialogs;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.Views.Dialogs;
using System.Windows.Controls;

namespace NullByte.Presentation.Tests.Views;

public sealed class MessageDialogViewTests
{
    [Fact]
    public void Constructed_ConfirmationDialog_UsesDefaultConfirmButton()
    {
        StaTestRunner.Run(() =>
        {
            var view = new MessageDialogView
            {
                DataContext = new MessageDialogViewModel(
                    "Confirm",
                    "Message",
                    DialogMessageKind.Confirmation)
            };

            var confirm = Assert.IsType<Button>(view.FindName("ConfirmButton"));
            var cancel = Assert.IsType<Button>(view.FindName("CancelButton"));
            Assert.True(confirm.IsDefault);
            Assert.NotNull(cancel);
        });
    }
}
