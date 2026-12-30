using System;
using AlisGames.Core;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AlisGames;

internal sealed class ParentForm : StackPanel
{
    private TextBlock Label(string text)
    {
        var label=new TextBlock { Text=text, TextWrapping=TextWrapping.Wrap, Foreground=Brushes.White };
        Children.Add(label);
        return label;
    }

    private Slider Amount(string name,int min,int max,int initial)
    {
        var label=Label("");
        var slider=new Slider
        {
            Minimum=min, Maximum=Math.Max(min+1,max), Value=Math.Min(max,initial),
            TickFrequency=1, IsSnapToTickEnabled=true, SmallChange=1,
            IsEnabled=max>min, Height=36
        };
        void Refresh() => label.Text=$"{name}   +{slider.Value:0}";
        slider.ValueChanged+=(_,_)=>Refresh();
        Refresh();
        Children.Add(slider);
        return slider;
    }

    // Null reports an incorrect password, empty text a completed initial setup.
    public ParentForm(Workshop game,ApplicationPage page,Action<string?> done)
    {
        AttemptGame? attempts=page switch
        {
            ApplicationPage.Flasks=>game.Flasks,
            ApplicationPage.Triples=>game.Triples,
            ApplicationPage.Beads=>game.Beads,
            ApplicationPage.Puzzle=>game.Puzzle,
            ApplicationPage.Honey=>game.Honey,
            _=>null
        };
        Spacing=8;
        bool setup=!game.HasPassword;
        var password=new TextBox { PasswordChar='●', MaxLength=128 };
        var repeat=new TextBox { PasswordChar='●', MaxLength=128 };
        Slider? resource=null, gems=null;
        if (setup)
            Label("Только для родителей. Введите минимум 6 символов дважды. Запомните пароль.");
        else
        {
            resource=attempts!=null
                ? Amount("Попытки",0,attempts.AttemptLimit-attempts.Attempts,1)
                : Amount("Энергия",1,Workshop.MaxEnergyGift,100);
            gems=Amount("Алмазы ◆",1,Workshop.MaxGemGift,100);
            Label("Родительский пароль");
        }
        Children.Add(password);
        if (setup) Children.Add(repeat);
        var error=Label("");
        error.Foreground=Brushes.LightPink;
        error.IsVisible=false;
        var button=new GameButton { Symbol="Подтвердить", Width=96, Background=Brush.Parse("#157468"),
            HorizontalAlignment=HorizontalAlignment.Center };
        Children.Add(button);
        button.Click+=(_,_) =>
        {
            string input=password.Text ?? "";
            if (setup)
            {
                if (input==repeat.Text && game.SetPassword(input)) { done(""); return; }
                error.IsVisible=true;
                error.Text="Проверьте длину и совпадение паролей.";
                password.Text=repeat.Text="";
                return;
            }
            int count=(int)resource!.Value, diamonds=(int)gems!.Value;
            int before=attempts?.Attempts??0;
            bool ok=page==ApplicationPage.Puzzle ? game.RefillPuzzle(input,count,diamonds) :
                page==ApplicationPage.Honey ? game.RefillHoney(input,count,diamonds) :
                page==ApplicationPage.Beads ? game.RefillBeads(input,count,diamonds) :
                page==ApplicationPage.Triples ? game.RefillTriples(input,count,diamonds) :
                page==ApplicationPage.Flasks ? game.RefillFlasks(input,count,diamonds) :
                page==ApplicationPage.Crystals ? game.RefillCrystals(input,count,diamonds) : game.Refill(input,count,diamonds);
            if (!ok) { done(null); return; }
            done(attempts!=null ? $"♥ +{attempts.Attempts-before}   ◆ +{diamonds}" : $"ϟ +{count}   ◆ +{diamonds}");
        };
    }
}
