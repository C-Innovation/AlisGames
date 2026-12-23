using AlisGames.Core;

namespace AlisGames.ViewModels;

public sealed class MagicViewModel : ViewModelBase
{
    public Workshop Game { get; set; } = new();
}
