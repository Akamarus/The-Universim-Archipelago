using UnityEngine;
using TheUniversim.Archipelago.Core.Connection;

namespace TheUniversim.Archipelago.Plugin.Bootstrap;

internal sealed partial class ClientCompositionRoot
{
    private const string Practice="ws://127.0.0.1:38281";
    private string _address="", _defaultAddress="", _seed="", _slotName="", _password="", _error="";
    private bool _collapsed, _loginOpen;

    private void ConnectMenu()
    {
        string address=_address.Trim();
        if(!address.Contains("://")) address="ws://"+address;
        if(!Uri.TryCreate(address,UriKind.Absolute,out var uri) ||
           (uri.Scheme!="ws" && uri.Scheme!="wss") || uri.Port<1 ||
           uri.UserInfo!="" || uri.PathAndQuery!="/" || uri.Fragment!="" ||
           !address.TrimEnd('/').EndsWith(":"+uri.Port,StringComparison.Ordinal))
        { _error="Enter server:port or wss://server:port."; return; }
        if(string.IsNullOrWhiteSpace(_slotName)) { _error="Enter your Archipelago slot name."; return; }
        _slotName=_slotName.Trim();
        if(_slotName.Length>16)
        {
            _error="Slot names allow 16 characters. Check your room for "+_slotName.Substring(0,16).Trim()+".";
            return;
        }
        var request=new ConnectionRequest(uri.Host,uri.Port,_slotName,_password,
            "universim-"+Guid.NewGuid().ToString("N"),uri.Scheme=="wss");
        if(!ConnectionEndpoint.CanTransmitPassword(request))
        { _error="Use wss:// for a remote room with a password."; return; }
        _play?.Dispose();
        _play=null;
        _error="";
        _show=false;
        _password="";
        string seed=address==_defaultAddress ? _seed : "";
        _play=new PlaySession(this,request,seed);
    }

    private void CancelLogin()
    {
        _play?.Dispose();
        _play=null;
    }

    private void DrawLogin()
    {
        float w=Math.Min(364,Screen.width-24);
        if(w<240) return;
        float x=Screen.width-w-12;
        if(_collapsed && !_worldEpoch.IsActive)
        {
            if(GUI.Button(new Rect(x,14,w,34),_play?.Online==true ? _play.Status : "Archipelago   /   Show login"))
                _collapsed=false;
            return;
        }
        bool active=_play!=null && !_play.Failed;
        var saved=GUI.color;
        var background=GUI.backgroundColor;
        GUI.color=new Color(.035f,.075f,.115f,.98f);
        GUI.DrawTexture(new Rect(x,14,w,active?190:326),Texture2D.whiteTexture);
        GUI.color=new Color(.35f,.91f,.81f);
        GUI.DrawTexture(new Rect(x,14,3,active?190:326),Texture2D.whiteTexture);
        var label=new GUIStyle(GUI.skin.label){richText=false,wordWrap=true,fontSize=14};
        label.normal.textColor=Color.white;
        GUI.Label(new Rect(x+15,25,w-185,26),"ARCHIPELAGO",label);
        GUI.color=Color.white;
        if(GUI.Button(new Rect(x+w-163,22,86,26),"Settings")) _settingsOpen=true;
        if(GUI.Button(new Rect(x+w-72,22,60,26),"Hide"))
        {
            if(_worldEpoch.IsActive) _loginOpen=false; else _collapsed=true;
        }
        if(active)
        {
            GUI.Label(new Rect(x+15,57,w-30,88),_play!.Status+
                (_play.Online?"\n"+_play.PacingName+" pacing. Start or load the matching AP planet.":"\nWait for Connected before loading a planet."),label);
            if(GUI.Button(new Rect(x+15,156,w-30,34),_play.Online?"Disconnect":"Cancel"))
                CancelLogin();
        }
        else
        {
            GUI.Label(new Rect(x+15,53,w-30,22),"Server and port",label);
            _address=GUI.TextField(new Rect(x+15,77,w-30,27),_address,256);
            GUI.Label(new Rect(x+15,113,w-30,22),"Slot name",label);
            _slotName=GUI.TextField(new Rect(x+15,137,w-30,27),_slotName,64);
            GUI.Label(new Rect(x+15,172,w-30,22),"Password (optional)",label);
            _password=GUI.PasswordField(new Rect(x+15,196,w-30,27),_password,'*',256);
            GUI.Label(new Rect(x+15,228,w-30,46),_error!=""?_error:_play?.Status??(_address==Practice?"Local practice room   /   No password":"Connect before loading your AP planet."),label);
            if(GUI.Button(new Rect(x+15,276,112,34),"Use practice"))
            {
                CancelLogin();
                _address=Practice; _slotName="Player"; _password=""; _error="";
            }
            GUI.backgroundColor=new Color(.35f,.91f,.81f);
            if(GUI.Button(new Rect(x+135,276,w-150,34),"Connect")) ConnectMenu();
            GUI.backgroundColor=background;
        }
        GUI.color=saved;
    }
}
