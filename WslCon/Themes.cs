using Nexer.Ui;

namespace WslCon;

public enum AppTheme
{
    Classic,
    Light,
    Dark,
}

/// <summary>Builds the colour themes offered under View > Theme. Classic is Nexer's Jexer-style default.</summary>
public static class Themes
{
    public static ColorTheme Create(AppTheme theme)
    {
        var result = new ColorTheme();
        var spec = theme switch
        {
            AppTheme.Light => Light,
            AppTheme.Dark => Dark,
            _ => null,
        };
        if (spec is not null) result.Load(new StringReader(spec));
        return result;
    }

    private const string Dark = """
        tdesktop.background = #3A3A3A on #1C1C1C
        twindow.border = bold #E4E4E4 on #262626
        twindow.background = #D0D0D0 on #262626
        twindow.border.inactive = #6C6C6C on #262626
        twindow.background.inactive = #A8A8A8 on #262626
        twindow.border.windowmove = bold #87D787 on #262626
        twindow.background.windowmove = #D0D0D0 on #262626
        twindow.border.modal = bold #E4E4E4 on #3A3A3A
        twindow.background.modal = #E4E4E4 on #3A3A3A
        twindow.border.modal.inactive = #808080 on #3A3A3A
        twindow.background.modal.inactive = #BCBCBC on #3A3A3A
        twindow.border.modal.windowmove = bold #87D787 on #3A3A3A
        tlabel = #D0D0D0 on #262626
        tlabel.mnemonic = bold #5FAFFF on #262626
        ttext = #D0D0D0 on #262626
        tbutton.inactive = #E4E4E4 on #005F87
        tbutton.active = bold #FFFFFF on #0087D7
        tbutton.disabled = #6C6C6C on #3A3A3A
        tbutton.mnemonic = bold #FFD75F on #005F87
        tbutton.mnemonic.highlighted = bold #FFD75F on #0087D7
        tfield.inactive = #D0D0D0 on #3A3A3A
        tfield.active = #FFFFFF on #4E4E4E
        tcheckbox.inactive = #D0D0D0 on #262626
        tcheckbox.active = bold #FFFFFF on #4E4E4E
        tcheckbox.mnemonic = bold #5FAFFF on #262626
        tcheckbox.mnemonic.highlighted = bold #FFD75F on #4E4E4E
        tradiobutton.inactive = #D0D0D0 on #262626
        tradiobutton.active = bold #FFFFFF on #4E4E4E
        tradiobutton.mnemonic = bold #5FAFFF on #262626
        tradiobutton.mnemonic.highlighted = bold #FFD75F on #4E4E4E
        tradiogroup.inactive = #A8A8A8 on #262626
        tradiogroup.active = bold #E4E4E4 on #262626
        tcombobox.inactive = #D0D0D0 on #3A3A3A
        tcombobox.active = #FFFFFF on #4E4E4E
        tspinner.inactive = #D0D0D0 on #3A3A3A
        tspinner.active = #FFFFFF on #4E4E4E
        tpanel.border = #808080 on #262626
        tmenu = #D0D0D0 on #303030
        tmenu.highlighted = #FFFFFF on #005F87
        tmenu.mnemonic = bold #5FAFFF on #303030
        tmenu.mnemonic.highlighted = bold #FFD75F on #005F87
        tmenu.disabled = #6C6C6C on #303030
        tprogressbar.complete = #0087D7 on #262626
        tprogressbar.incomplete = #4E4E4E on #262626
        tscroller.bar = #4E4E4E on #262626
        tscroller.arrows = #D0D0D0 on #4E4E4E
        tlist = #D0D0D0 on #262626
        tlist.selected = #FFFFFF on #005F87
        tlist.unreadable = #AF5F5F on #262626
        tlist.inactive = #A8A8A8 on #262626
        tlist.selected.inactive = #D0D0D0 on #4E4E4E
        ttreeview = #D0D0D0 on #262626
        ttreeview.expandbutton = bold #87D787 on #262626
        ttreeview.selected = #FFFFFF on #005F87
        ttreeview.unreadable = #AF5F5F on #262626
        ttreeview.inactive = #A8A8A8 on #262626
        ttreeview.selected.inactive = #D0D0D0 on #4E4E4E
        tstatusbar.text = #D0D0D0 on #303030
        tstatusbar.button = bold #5FAFFF on #303030
        tstatusbar.selected = #FFFFFF on #005F87
        teditor = #D0D0D0 on #262626
        teditor.selected = #FFFFFF on #005F87
        teditor.margin = #808080 on #303030
        ttable.inactive = #D0D0D0 on #262626
        ttable.active = #FFFFFF on #4E4E4E
        ttable.selected = bold #FFFFFF on #005F87
        ttable.label = #D0D0D0 on #3A3A3A
        ttable.label.selected = bold #5FAFFF on #3A3A3A
        ttable.border = #808080 on #262626
        tsplitpane = #808080 on #262626
        """;

    private const string Light = """
        tdesktop.background = #BCBCBC on #D0D0D0
        twindow.border = bold #005F87 on #EEEEEE
        twindow.background = #1C1C1C on #EEEEEE
        twindow.border.inactive = #8A8A8A on #EEEEEE
        twindow.background.inactive = #4E4E4E on #EEEEEE
        twindow.border.windowmove = bold #008700 on #EEEEEE
        twindow.background.windowmove = #1C1C1C on #EEEEEE
        twindow.border.modal = bold #005F87 on #FFFFFF
        twindow.background.modal = #1C1C1C on #FFFFFF
        twindow.border.modal.inactive = #8A8A8A on #FFFFFF
        twindow.background.modal.inactive = #4E4E4E on #FFFFFF
        twindow.border.modal.windowmove = bold #008700 on #FFFFFF
        tlabel = #1C1C1C on #EEEEEE
        tlabel.mnemonic = bold #0055AA on #EEEEEE
        ttext = #1C1C1C on #EEEEEE
        tbutton.inactive = #1C1C1C on #AFD7FF
        tbutton.active = bold #FFFFFF on #0087D7
        tbutton.disabled = #8A8A8A on #DADADA
        tbutton.mnemonic = bold #AF0000 on #AFD7FF
        tbutton.mnemonic.highlighted = bold #FFFF87 on #0087D7
        tfield.inactive = #1C1C1C on #FFFFFF
        tfield.active = #000000 on #D7EBFF
        tcheckbox.inactive = #1C1C1C on #EEEEEE
        tcheckbox.active = bold #000000 on #D7EBFF
        tcheckbox.mnemonic = bold #0055AA on #EEEEEE
        tcheckbox.mnemonic.highlighted = bold #AF0000 on #D7EBFF
        tradiobutton.inactive = #1C1C1C on #EEEEEE
        tradiobutton.active = bold #000000 on #D7EBFF
        tradiobutton.mnemonic = bold #0055AA on #EEEEEE
        tradiobutton.mnemonic.highlighted = bold #AF0000 on #D7EBFF
        tradiogroup.inactive = #4E4E4E on #EEEEEE
        tradiogroup.active = bold #005F87 on #EEEEEE
        tcombobox.inactive = #1C1C1C on #FFFFFF
        tcombobox.active = #000000 on #D7EBFF
        tspinner.inactive = #1C1C1C on #FFFFFF
        tspinner.active = #000000 on #D7EBFF
        tpanel.border = #8A8A8A on #EEEEEE
        tmenu = #1C1C1C on #FFFFFF
        tmenu.highlighted = #FFFFFF on #0087D7
        tmenu.mnemonic = bold #0055AA on #FFFFFF
        tmenu.mnemonic.highlighted = bold #FFFF87 on #0087D7
        tmenu.disabled = #A8A8A8 on #FFFFFF
        tprogressbar.complete = #0087D7 on #EEEEEE
        tprogressbar.incomplete = #BCBCBC on #EEEEEE
        tscroller.bar = #BCBCBC on #EEEEEE
        tscroller.arrows = #1C1C1C on #D0D0D0
        tlist = #1C1C1C on #FFFFFF
        tlist.selected = #FFFFFF on #0087D7
        tlist.unreadable = #AF0000 on #FFFFFF
        tlist.inactive = #4E4E4E on #FFFFFF
        tlist.selected.inactive = #1C1C1C on #D0D0D0
        ttreeview = #1C1C1C on #FFFFFF
        ttreeview.expandbutton = bold #008700 on #FFFFFF
        ttreeview.selected = #FFFFFF on #0087D7
        ttreeview.unreadable = #AF0000 on #FFFFFF
        ttreeview.inactive = #4E4E4E on #FFFFFF
        ttreeview.selected.inactive = #1C1C1C on #D0D0D0
        tstatusbar.text = #1C1C1C on #D0D0D0
        tstatusbar.button = bold #0055AA on #D0D0D0
        tstatusbar.selected = #FFFFFF on #0087D7
        teditor = #1C1C1C on #FFFFFF
        teditor.selected = #FFFFFF on #0087D7
        teditor.margin = #8A8A8A on #EEEEEE
        ttable.inactive = #1C1C1C on #FFFFFF
        ttable.active = #000000 on #D7EBFF
        ttable.selected = bold #FFFFFF on #0087D7
        ttable.label = #1C1C1C on #DADADA
        ttable.label.selected = bold #0055AA on #DADADA
        ttable.border = #8A8A8A on #EEEEEE
        tsplitpane = #8A8A8A on #EEEEEE
        """;
}
