using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Controls;
using NullByte.Presentation.Interfaces.Enhanced.Editor;
using NullByte.Presentation.Interfaces.Enhanced.Views.Editor;

namespace NullByte.Presentation.Tests.Views;

public sealed class EditorShortcutsDialogViewTests
{
    [Fact]
    public void Constructed_Dialog_PresentsShortcutsAndNotesInTwoColumns()
    {
        StaTestRunner.Run(() =>
        {
            var view = new EditorShortcutsDialogView
            {
                DataContext = new EditorShortcutsDialogViewModel()
            };

            var grid = Assert.IsType<Grid>(view.FindName("ContentGrid"));
            Assert.Equal(2, grid.ColumnDefinitions.Count);
            Assert.Equal(new GridLength(250), grid.ColumnDefinitions[0].Width);
            Assert.Equal(new GridLength(1, GridUnitType.Star), grid.ColumnDefinitions[1].Width);
            Assert.IsType<ItemsControl>(view.FindName("ShortcutList"));
            Assert.IsType<ItemsControl>(view.FindName("NoteList"));
            var confirm = Assert.IsType<Button>(view.FindName("ConfirmButton"));
            Assert.True(confirm.IsDefault);
        });
    }
}
