using System;
using Avalonia.Controls;

namespace AlisGames;

internal static class DialogBackdrop
{
    // Only the shade itself counts. Children, including scrollable dialog content, keep their input.
    internal static void Bind(Border shade,GameButton close,Action dismiss)
    {
        shade.PointerPressed+=(_,e)=>{
            if(!close.IsEffectivelyVisible || !close.IsEffectivelyEnabled || e.Source!=shade || !e.GetCurrentPoint(shade).Properties.IsLeftButtonPressed) return;
            e.Handled=true;
            dismiss();
        };
    }
}
