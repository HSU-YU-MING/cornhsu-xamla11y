# How to fix each finding

[中文](修法.md)

One section per finding: what it looks like, what to write instead. Why it is a finding and which criterion it goes with is in
[standards.md](standards.md); what WPF does was measured ([WPF實測.md](WPF實測.md), Chinese).

## missing-name

A control with an icon and nothing else. A ToolTip is not the name.

```xml
<!-- before -->
<Button ToolTip="Delete"><Path Data="{StaticResource TrashIcon}"/></Button>
<!-- after -->
<Button ToolTip="Delete" AutomationProperties.Name="Delete"><Path Data="{StaticResource TrashIcon}"/></Button>
```

Many icon buttons that all have a ToolTip: one style can use it as the name.

```xml
<Style TargetType="Button" x:Key="IconButton">
  <Setter Property="AutomationProperties.Name" Value="{Binding ToolTip, RelativeSource={RelativeSource Self}}"/>
</Style>
```

The same control on every row: bind the name, so that the rows do not sound alike.

```xml
<CheckBox IsChecked="{Binding Notify}" AutomationProperties.Name="{Binding FolderLabel, StringFormat=Notify for {0}}"/>
```

A disabled Button that is only a picture next to a text: do not name it (the screen reader would say the same thing twice). Use a `Path`
or an `Image` instead, or suppress it with the reason.

Microsoft: [setting the accessible name on a button](https://learn.microsoft.com/en-us/accessibility-tools-docs/items/wpf/button_name).

## text-not-in-name

The text is inside a panel, and WPF only takes the name from a string, a `TextBlock` or a `ContentControl`.

```xml
<!-- before -->
<Button><StackPanel Orientation="Horizontal"><Image Source="save.png"/><TextBlock Text="Save"/></StackPanel></Button>
<!-- after -->
<Button AutomationProperties.Name="Save"><StackPanel Orientation="Horizontal"><Image Source="save.png"/><TextBlock Text="Save"/></StackPanel></Button>
```

When the text is bound, bind the name to the same property. `xamla11y fix` does this when there is only one text.

A tab, a list item and a hyperlink do not end up empty: the name is the type name, or a space. Same fix.

```xml
<!-- before: read as System.Windows.Controls.TabItem … -->
<TabItem><TabItem.Header><StackPanel Orientation="Horizontal"><Image Source="home.png"/><TextBlock Text="Home"/></StackPanel></TabItem.Header></TabItem>
<!-- after -->
<TabItem AutomationProperties.Name="Home"><TabItem.Header><StackPanel Orientation="Horizontal"><Image Source="home.png"/><TextBlock Text="Home"/></StackPanel></TabItem.Header></TabItem>
```

## meaningless-name

```xml
<!-- before: NVDA reads nothing, or "System dot Windows dot Controls dot Tab Item" -->
<Button FontFamily="Segoe MDL2 Assets" Content="&#xE74D;"/>
<TabItem><TabItem.Header><Image Source="home.png"/></TabItem.Header></TabItem>
<!-- after -->
<Button FontFamily="Segoe MDL2 Assets" Content="&#xE74D;" AutomationProperties.Name="Delete"/>
<TabItem AutomationProperties.Name="Home"><TabItem.Header><Image Source="home.png"/></TabItem.Header></TabItem>
```

A link whose content is an element, not text. When that element shows text, as here, the finding is `text-not-in-name`; when it
shows none (an image), `meaningless-name`. The fix is the same:

```xml
<TextBlock><Hyperlink Command="{Binding Open}"><InlineUIContainer><TextBlock Text="{Binding Title}"/></InlineUIContainer></Hyperlink></TextBlock>
<!-- either -->
<TextBlock><Hyperlink Command="{Binding Open}"><Run Text="{Binding Title, Mode=OneWay}"/></Hyperlink></TextBlock>
<!-- or -->
<TextBlock><Hyperlink Command="{Binding Open}" AutomationProperties.Name="{Binding Title}"><InlineUIContainer><TextBlock Text="{Binding Title}"/></InlineUIContainer></Hyperlink></TextBlock>
```

`Mode=OneWay` matters: `Run.Text` binds TwoWay by default and throws on a read-only property.

## input-no-name

`Label.Target` only moves focus with the access key. Give the field the label as its name.

```xml
<!-- before -->
<Label Content="_Name" Target="{Binding ElementName=NameBox}"/>
<TextBox x:Name="NameBox"/>
<!-- after -->
<Label x:Name="NameLabel" Content="_Name" Target="{Binding ElementName=NameBox}"/>
<TextBox x:Name="NameBox" AutomationProperties.LabeledBy="{Binding ElementName=NameLabel}"/>
```

Without a visible label (a search box): `AutomationProperties.Name="Search"`.
Microsoft: [edit field](https://learn.microsoft.com/en-us/accessibility-tools-docs/items/wpf/edit_name),
[combo box](https://learn.microsoft.com/en-us/accessibility-tools-docs/items/wpf/combobox_name).

## list-no-name

```xml
<!-- before -->
<TextBlock Text="Files"/><ListBox ItemsSource="{Binding Files}"/>
<!-- after -->
<TextBlock x:Name="FilesLabel" Text="Files"/>
<ListBox ItemsSource="{Binding Files}" AutomationProperties.LabeledBy="{Binding ElementName=FilesLabel}"/>
```

## widget-no-name

The same for a `ProgressBar`, a `Calendar`, a `Menu` or a `ToolBar` (a string in `ToolBar.Header` is its name too).

## item-type-name

Items made from data are named by `ToString()`. Every item of a class without one is read as `MyApp.Models.Note`, also with
`DisplayMemberPath`.

Simplest, and it works for every list of that class:

```csharp
public override string ToString() => Title;
```

Or per list, in the style of the items:

```xml
<!-- before -->
<ListBox ItemsSource="{Binding Notes}" DisplayMemberPath="Title"/>
<!-- after -->
<ListBox ItemsSource="{Binding Notes}" DisplayMemberPath="Title">
  <ListBox.ItemContainerStyle>
    <Style TargetType="ListBoxItem"><Setter Property="AutomationProperties.Name" Value="{Binding Title}"/></Style>
  </ListBox.ItemContainerStyle>
</ListBox>
```

Careful with the style:

- If the list, or a style of the list, **already has an `ItemContainerStyle`** (`RowStyle` for a `DataGrid`), add the Setter to that one. A
  second one replaces it and the list loses its look.
- If a theme styles the items, base yours on it: `BasedOn="{StaticResource {x:Type ListBoxItem}}"`. For a `ListView` with a
  `GridView` that is `BasedOn="{StaticResource {x:Static GridView.GridViewItemContainerStyleKey}}"`.
- The container is `ListViewItem`, `ComboBoxItem`, `TreeViewItem`, `TabItem`, `MenuItem` or `DataGridRow`.
- A closed `ComboBox` says its selected item the same way (run with NVDA): it is not only the open list. Both fixes work there.

## silent-tab-stop

`ContentControl` and `Control` take keyboard focus by default and have no AutomationPeer.

```xml
<!-- before -->
<ContentControl Content="{Binding CurrentPage}"/>
<!-- after: it only holds other controls -->
<ContentControl Content="{Binding CurrentPage}" Focusable="False"/>
```

When your code calls `Focus()` on it (after navigating, say), use `IsTabStop="False"` instead.

A control of your own that people operate needs a peer (or derive from `Button`, which has one):

```csharp
protected override AutomationPeer OnCreateAutomationPeer() => new CardAutomationPeer(this);

sealed class CardAutomationPeer(Card owner) : FrameworkElementAutomationPeer(owner), IInvokeProvider
{
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;
    protected override string GetClassNameCore() => nameof(Card);
    public override object? GetPattern(PatternInterface pattern) => pattern == PatternInterface.Invoke ? this : base.GetPattern(pattern);
    public void Invoke() => ((Card)Owner).Open();
}
```

## name-differs

The name has to contain the text people see. Start with it and add the rest, or drop the name when the text is enough.

```xml
<!-- before -->
<Button Content="Browse" AutomationProperties.Name="Choose a folder"/>
<!-- after -->
<Button Content="Browse" AutomationProperties.Name="Browse for the input folder"/>
```

Upper and lower case, punctuation and the access key do not matter. Single letters and symbols (`B`, `×`) are not compared.

## recorded-missing-name

A successful accessibility tree read returned an empty name for this interactive node. Label the control in the application and record the task again.

To reproduce, use [`missing-name.json`](../samples/demo/recordings/missing-name.json) for the failing case and [`normal.json`](../samples/demo/recordings/normal.json) for the corrected dialog.

See [`recording`](recordings.md) for the command.

## symbol-name

```xml
<!-- before: NVDA reads "times, button" -->
<Button Content="×"/>
<!-- after -->
<Button Content="×" AutomationProperties.Name="Close"/>
```

## same-name

```xml
<!-- before -->
<Button Content="Browse…" Command="{Binding BrowseInput}"/>
<Button Content="Browse…" Command="{Binding BrowseOutput}"/>
<!-- after -->
<Button Content="Browse…" AutomationProperties.Name="Browse for the input folder" Command="{Binding BrowseInput}"/>
<Button Content="Browse…" AutomationProperties.Name="Browse for the output folder" Command="{Binding BrowseOutput}"/>
```

The name should start with the visible text, so that speech input still works (2.5.3).

## mouse-only

```xml
<!-- before -->
<Border MouseLeftButtonUp="OnOpen"><TextBlock Text="Open"/></Border>
<!-- after: a Button without the look of one -->
<Button Click="OnOpen" Content="Open">
  <Button.Template><ControlTemplate TargetType="Button"><Border Background="Transparent"><ContentPresenter/></Border></ControlTemplate></Button.Template>
</Button>
```

Change the handler's second parameter to `RoutedEventArgs`: `Click` does not take a `MouseButtonEventArgs` handler. With a command, the
same thing inside a `DataTemplate`:

```xml
<Button Command="{Binding OpenCommand}" AutomationProperties.Name="{Binding Title}">
  <Button.Template><ControlTemplate TargetType="Button"><Border Background="Transparent"><ContentPresenter/></Border></ControlTemplate></Button.Template>
  <TextBlock Text="{Binding Title}" Style="{StaticResource LinkText}"/>
</Button>
```

Keep the look by keeping the element with the style inside the Button; keep the focus visual (see [focus-not-visible](#focus-not-visible)).

## not-in-tab-order

Remove `IsTabStop="False"` / `Focusable="False"`, or give the same action a keyboard shortcut (`KeyBinding`) or another control that
Tab reaches.

## task-node-unreachable

The complete keyboard sequence never focused a node required by the task. Provide a keyboard path to the required node, then record the full sequence again.

To reproduce, use [`unreachable.json`](../samples/demo/recordings/unreachable.json) for the failing case and [`normal.json`](../samples/demo/recordings/normal.json) for the corrected dialog.

See [`recording`](recordings.md) for the command.

## dialog-focus-not-restored

Focus was observed before and after closing, and it did not return to the control that opened the dialog. Restore focus to the opener after the dialog closes, then record both focus observations again.

To reproduce, use [`wrong-return.json`](../samples/demo/recordings/wrong-return.json) for the failing case and [`normal.json`](../samples/demo/recordings/normal.json) for the corrected dialog.

See [`recording`](recordings.md) for the command.

## focus-not-visible

Leave `FocusVisualStyle` alone, or draw focus in the template.

```xml
<!-- before -->
<Setter Property="FocusVisualStyle" Value="{x:Null}"/>
<!-- after: in the ControlTemplate -->
<Trigger Property="IsKeyboardFocused" Value="True">
  <Setter TargetName="Frame" Property="BorderBrush" Value="{DynamicResource {x:Static SystemColors.HighlightBrushKey}}"/>
</Trigger>
```

## small-target

Make it at least 24 × 24, or leave room around it (24 between the centres of two small targets).
