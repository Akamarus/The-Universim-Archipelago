using BepInEx.Configuration;
using UnityEngine;
using TheUniversim.Archipelago.Plugin.Hooks;

namespace TheUniversim.Archipelago.Plugin.Bootstrap;

internal sealed partial class ClientCompositionRoot
{
    private ConfigEntry<bool> _right=null!, _large=null!, _activity=null!, _warn=null!, _openTracker=null!, _basic=null!;
    private ConfigEntry<int> _noticeSeconds=null!;
    private ConfigEntry<string> _bindings=null!;
    private bool _settingsOpen;
    private int _settingsTab;
    private static readonly string[] Actions={"Settings","Basic mode","Login / disconnect","Tracker","Next tab","Previous page","Next page"};
    private static readonly KeyCode[] Choices={
        KeyCode.F1,KeyCode.F2,KeyCode.F3,KeyCode.F4,KeyCode.F5,KeyCode.F6,
        KeyCode.F7,KeyCode.F8,KeyCode.F9,KeyCode.F10,KeyCode.F11,KeyCode.F12,
        KeyCode.PageUp,KeyCode.PageDown,KeyCode.Home,KeyCode.End
    };
    private readonly int[] _keys={5,6,7,8,9,12,13};
    private KeyCode Key(int action)=>Choices[_keys[action]];
    private bool Pressed(int action)=>Input.GetKeyDown(Key(action));

    private void ConfigurePreferences(ConfigFile config)
    {
        _right=config.Bind("Display","TrackerRight",false,"Place the tracker on the right.");
        _large=config.Bind("Display","LargeText",false,"Use larger tracker text.");
        _openTracker=config.Bind("Display","OpenOnLoad",false,"Show tracker when the planet loads.");
        _activity=config.Bind("Display","Activity",true,"Show received and sent item notices.");
        _noticeSeconds=config.Bind("Display","NoticeSeconds",6,
            new ConfigDescription("Time each notification stays visible.",new AcceptableValueRange<int>(2,12)));
        _warn=config.Bind("Gameplay","InvasionWarning",true,"Confirm manual Plastic research before queuing.");
        _basic=config.Bind("Gameplay","BasicSupplyMode",false,"Prefer basic supply buildings and cheaper new homes in rocket games.");
        _bindings=config.Bind("Controls","Keys","F6,F7,F8,F9,F10,PageUp,PageDown","Change these shortcuts in AP settings.");
        var map=_bindings.Value.Split(',').Select(s=>Array.FindIndex(Choices,k=>k.ToString()==s)).ToArray();
        if(map.Length==_keys.Length && map.All(i=>i>=0) && map.Distinct().Count()==map.Length)
            map.CopyTo(_keys,0);
    }

    private void DrawPreferences()
    {
        float width=Math.Min(420,Screen.width-24);
        if(width<240) return;
        float x=Screen.width-width-12;
        var color=GUI.color;
        GUI.color=new Color(.035f,.075f,.115f,.99f);
        GUI.DrawTexture(new Rect(x,14,width,434),Texture2D.whiteTexture);
        GUI.color=new Color(.35f,.91f,.81f);
        GUI.DrawTexture(new Rect(x,14,3,434),Texture2D.whiteTexture);
        GUI.color=Color.white;
        var text=new GUIStyle(GUI.skin.label){fontSize=14,wordWrap=true,richText=false};
        text.normal.textColor=Color.white;
        GUI.Label(new Rect(x+15,23,width-100,25),"ARCHIPELAGO   /   Settings",text);
        if(GUI.Button(new Rect(x+width-76,21,62,27),"Done")) _settingsOpen=false;
        _settingsTab=GUI.Toolbar(new Rect(x+14,57,width-28,28),_settingsTab,new[]{"Preferences","Keys","Room rates","EnergyLink"});
        float y=96;
        bool Row(string label,string value)
        {
            GUI.Label(new Rect(x+15,y+3,width-143,26),label,text);
            bool click=GUI.Button(new Rect(x+width-123,y,109,26),value);
            y+=33;
            return click;
        }
        void Toggle(string label,ConfigEntry<bool> entry,string yes="On",string no="Off")
        {
            if(Row(label,entry.Value?yes:no)) entry.Value=!entry.Value;
        }
        if(_settingsTab==0)
        {
            Toggle("Tracker position",_right,"Right","Left");
            if(Row("Tracker text",_large.Value?"Large":"Normal"))
            {
                _large.Value=!_large.Value;
                _body=_heading=null;
            }
            Toggle("Show tracker on load",_openTracker);
            Toggle("Item notices",_activity);
            if(!_activity.Value) _notices.Clear();
            if(Row("Notice duration",_noticeSeconds.Value+" seconds"))
                _noticeSeconds.Value=_noticeSeconds.Value>=12?2:_noticeSeconds.Value+2;
            Toggle("Invasion warning",_warn);
            Toggle("Rocket building mode",_basic,"Basic","Normal");
            _play?.ApplyPreferences();
            if(ResearchHooks.Rules is { } current)
            {
                current.WarnBeforeInvasion=_warn.Value;
                if(current.Rocket && current.BasicSupplyMode!=_basic.Value) current.ToggleSupplyMode();
            }
            GUI.Label(new Rect(x+15,y+3,width-30,95),
                "Basic mode uses lower tiers for new supply sites and homes. Reopen construction after switching. Existing orders stay unchanged.\nInvasion warnings ask before queuing Plastic.",text);
        }
        else if(_settingsTab==1)
        {
            for(int i=0;i<Actions.Length;i++)
            {
                if(!Row(Actions[i],Key(i).ToString())) continue;
                int next=_keys[i];
                do next=(next+1)%Choices.Length; while(_keys.Contains(next));
                _keys[i]=next;
                _bindings.Value=string.Join(",",_keys.Select(n=>Choices[n].ToString()));
            }
            if(GUI.Button(new Rect(x+15,y+3,width-30,27),"Restore default keys"))
            {
                new[]{5,6,7,8,9,12,13}.CopyTo(_keys,0);
                _bindings.Value=string.Join(",",_keys.Select(n=>Choices[n].ToString()));
            }
            GUI.Label(new Rect(x+15,y+36,width-30,48),"Click to cycle through unused AP keys. Esc closes settings.",text);
        }
        else if (_settingsTab==3)
        {
            if (_play != null && _play.Online && _worldEpoch.IsActive)
            {
                if (!_play.EnergyAllowed) GUI.Label(new Rect(x+15,y,width-30,32),"Disabled by this slot’s YAML.",text);
                else if (Row("Automatic sharing",_play.EnergyEnabled ? "On" : "Off"))
                    _play.EnergyEnabled = !_play.EnergyEnabled;
            }
            else GUI.Label(new Rect(x+15,y,width-30,32),"Connect and load your planet to enable.",text);
            GUI.Label(new Rect(x+15,y+40,width-30,260),
                "Share battery power with your AP team this session. Requires a working battery and your own first generator output.\n\n"+
                "Above 80%   Send surplus\nBelow 20%   Request power\nLimit   100 units per 10 seconds per town\n1 unit = 1 MJ\n\n"+
                (_play?.EnergyStatus ?? "Off"),text);
        }
        else
        {
            GUI.Label(new Rect(x+15,y,width-30,340),
                (_play?.PacingSummary??"Connect to see your room settings.")+
                "\n\nPacing comes from the player YAML. Changes require a new seed.",text);
        }
        GUI.color=color;
    }
}
