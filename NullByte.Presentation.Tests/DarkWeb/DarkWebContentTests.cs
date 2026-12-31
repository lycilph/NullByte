using NullByte.Presentation.Content;
using NullByte.Presentation.Interfaces.Enhanced.Views.DarkWeb;
using NullByte.Presentation.Tests.Infrastructure;
using System.Globalization;
using System.Windows.Media.Imaging;

namespace NullByte.Presentation.Tests.DarkWeb;

public sealed class DarkWebContentTests
{
    [Fact]
    public void CheckedInPrograms_EachHaveEmbeddedPngArtwork()
    {
        var setup = new ContentLoader().LoadDefault();
        Assert.NotEmpty(setup.Content.Programs);

        StaTestRunner.Run(() =>
        {
            var converter = new ProgramIdToArtConverter();
            foreach (var program in setup.Content.Programs)
            {
                var image = converter.Convert(program.Id, typeof(BitmapImage), null!, CultureInfo.InvariantCulture);
                var bitmap = Assert.IsType<BitmapImage>(image);
                Assert.Equal(256, bitmap.PixelWidth);
                Assert.Equal(256, bitmap.PixelHeight);
            }
        });
    }

    [Fact]
    public void Converter_UnknownProgramId_ReturnsNullWithoutFallbackArt()
    {
        StaTestRunner.Run(() =>
        {
            var converter = new ProgramIdToArtConverter();

            Assert.Null(converter.Convert("unknown-program", typeof(BitmapImage), null!, CultureInfo.InvariantCulture));
            Assert.Null(converter.Convert(string.Empty, typeof(BitmapImage), null!, CultureInfo.InvariantCulture));
        });
    }
}
