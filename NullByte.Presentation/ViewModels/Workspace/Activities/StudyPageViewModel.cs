using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.GameRuntime;

namespace NullByte.ViewModels.Workspace.Activities;

public sealed partial class StudyPageViewModel(IGameSession session) : CoursePageViewModel(session)
{
    protected override ActivityArea Area => ActivityArea.Study;
}
