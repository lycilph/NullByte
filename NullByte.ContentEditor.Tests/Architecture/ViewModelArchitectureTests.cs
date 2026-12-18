using NullByte.ContentEditor.ViewModels.Graph;
using NullByte.ContentEditor.ViewModels.Shell;
using NullByte.ContentEditor.ViewModels.Workspace;
using System.Reflection;
using System.Windows;

namespace NullByte.ContentEditor.Tests.Architecture;

public sealed class ViewModelArchitectureTests
{
    [Fact]
    public void ViewModels_PublicContracts_DoNotExposeWpfControls()
    {
        var viewModels = new[]
        {
            typeof(ShellViewModel),
            typeof(WorkspaceViewModel),
            typeof(GraphViewModel)
        };

        foreach (var viewModel in viewModels)
        {
            var publicPropertyTypes = viewModel.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Select(property => property.PropertyType);
            var constructorParameterTypes = viewModel.GetConstructors()
                .SelectMany(constructor => constructor.GetParameters())
                .Select(parameter => parameter.ParameterType);

            Assert.DoesNotContain(publicPropertyTypes.Concat(constructorParameterTypes),
                type => typeof(FrameworkElement).IsAssignableFrom(type));
        }
    }
}
