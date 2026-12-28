using System.Collections.Generic;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace AlisGames;

public sealed class GameButton : Button
{
    protected override System.Type StyleKeyOverride => typeof(Button);
    private static readonly Dictionary<string,string> Paths = new()
    {
        ["Увеличить"]="M15 15 L22 22 M17 10 A7 7 0 1 1 3 10 A7 7 0 1 1 17 10 M6 10 H14 M10 6 V14",
        ["Уменьшить"]="M15 15 L22 22 M17 10 A7 7 0 1 1 3 10 A7 7 0 1 1 17 10 M6 10 H14",
        ["Образец"]="M2 4 H22 V20 H2 Z M2 17 L9 10 14 15 17 12 22 17 M17 8 A1 1 0 1 1 15 8 A1 1 0 1 1 17 8",
        ["Назад"]="M12 3 L3 12 12 21 M3 12 H22",
        ["Закрыть"]="M5 5 L19 19 M5 19 L19 5",
        ["Главное меню"]="M2 11 L12 2 22 11 M5 9 V22 H10 V15 H14 V22 H19 V9",
        ["Настройки"]="M3 6 H8 M12 6 H21 M3 17 H14 M18 17 H21 M8 3 H12 V9 H8 Z M14 14 H18 V20 H14 Z",
        ["Хранилище карт"]="M8 3 H22 V21 H8 Z M5 6 L1 7 5 22 M15 7 L18 12 15 17 12 12 Z",
        ["Склад"]="M2 8 L12 3 22 8 12 13Z M2 8 V18 L12 23 22 18 V8 M12 13 V23 M7 6 L17 11",
        ["Коллекции"]="M12 6 Q7 2 2 4 V20 Q7 18 12 22 Q17 18 22 20 V4 Q17 2 12 6 V22",
        ["Выключить звук"]="M3 9 H7 L13 4 V20 L7 15 H3 Z M16 9 Q19 12 16 15 M19 6 Q25 12 19 18",
        ["Включить звук"]="M3 9 H7 L13 4 V20 L7 15 H3 Z M17 9 L23 15 M17 15 L23 9",
        ["Обмен"]="M3 7 H21 L16 2 M21 17 H3 L8 22",
        ["Убрать"]="M2 6 H22 M9 6 V3 H15 V6 M5 6 L7 22 H17 L19 6 M10 10 V17 M14 10 V17",
        ["Автообъединение"]="M3 21 L15 9 18 12 6 24Z M6 4 V10 M3 7 H9 M18 1 V7 M15 4 H21 M20 16 V22 M17 19 H23",
        ["Начать заново"]="M3 3 V10 H10 M3 10 A9 9 0 1 1 5 18",
        ["Завершить"]="M3 12 L9 18 22 4",
        ["Подтвердить"]="M3 12 L9 18 22 4",
        ["Сложность"]="M3 21 V16 H7 V21Z M10 21 V10 H14 V21Z M17 21 V4 H21 V21Z",
        ["Играть"]="M6 3 L21 12 6 21 Z"
    };

    private string symbol = "";
    public string Symbol
    {
        get => symbol;
        set
        {
            if (value == symbol) return;
            symbol = value;
            AutomationProperties.SetName(this,value);
            ToolTip.SetTip(this,value);
            Content = new Path { Data=Geometry.Parse(Paths[value]), Stroke=Brushes.White,
                StrokeThickness=2, StrokeLineCap=PenLineCap.Round, StrokeJoin=PenLineJoin.Round,
                Stretch=Stretch.Uniform, Width=22, Height=22 };
        }
    }

    public GameButton()
    {
        Background = Brush.Parse("#53427F");
        CornerRadius = new(14);
        Width = Height = 44;
        Padding = new(6);
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;
    }
}
