namespace UniversalBeacon.Sample.Views;

/// <summary>
/// A row with the name of a value and the value itself, aligned in columns.
/// </summary>
public class ValueRow : Grid
{
    public static readonly BindableProperty TitleProperty = BindableProperty.Create(
        nameof(Title), typeof(string), typeof(ValueRow), string.Empty,
        propertyChanged: (bindable, _, value) => ((ValueRow)bindable)._title.Text = (string)value);

    public static readonly BindableProperty ValueProperty = BindableProperty.Create(
        nameof(Value), typeof(string), typeof(ValueRow), string.Empty,
        propertyChanged: (bindable, _, value) => ((ValueRow)bindable)._value.Text = (string)value);

    private readonly Label _title = new();
    private readonly Label _value = new() { LineBreakMode = LineBreakMode.CharacterWrap };

    public ValueRow()
    {
        ColumnDefinitions = [new ColumnDefinition(120), new ColumnDefinition(GridLength.Star)];
        ColumnSpacing = 8;
        _title.SetDynamicResource(StyleProperty, "CaptionLabel");
        _value.SetDynamicResource(StyleProperty, "ValueLabel");
        this.Add(_title);
        this.Add(_value, 1);
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Value
    {
        get => (string)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }
}
