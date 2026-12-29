using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Rewired;

namespace TracerCam
{
    // Never persist Rewired's player index, joystick order or session id.
    // A controller with no instance id can be resolved by model only if unique.
    internal sealed class ControllerButton
    {
        internal readonly Guid Instance;
        internal readonly string Model, Device, Label;
        internal readonly int Element;
        private readonly Guid modelId;
        private ControllerButton(Guid instance,string model,int element,string device,string label)
        {
            Instance=instance; Model=model; Element=element; Device=device; Label=label;
            Guid.TryParseExact(model,"N",out modelId);
        }

        private static string ModelOf(Joystick stick)
        {
            return stick.hardwareTypeGuid!=Guid.Empty ? stick.hardwareTypeGuid.ToString("N") :
                string.IsNullOrEmpty(stick.hardwareIdentifier) ? stick.name : stick.hardwareIdentifier;
        }

        private static string Short(string value,int length)
        {
            if(string.IsNullOrEmpty(value))return "";
            value=value.Replace('<','(').Replace('>',')').Replace('\n',' ').Replace('\r',' ').Trim();
            return value.Length<=length?value:value.Substring(0,length-1)+"…";
        }

        internal string ButtonName
        {
            get{return string.IsNullOrEmpty(Label)?"Button "+Element:Short(Label,24);}
        }
        internal string DeviceName
        {
            get{return string.IsNullOrEmpty(Device)?"Controller":Short(Device,26);}
        }

        internal static bool Same(ControllerButton left,ControllerButton right)
        {
            return left==right || left!=null && right!=null && left.Save()==right.Save();
        }

        internal bool Conflicts(ControllerButton other)
        {
            if(other==null || Element!=other.Element)return false;
            if(Instance!=Guid.Empty && other.Instance!=Guid.Empty)return Instance==other.Instance;
            return string.Equals(Model,other.Model,StringComparison.Ordinal);
        }

        internal Joystick Match(IList<Joystick> sticks)
        {
            if(sticks==null)return null;
            Joystick found=null;
            for(int i=0;i<sticks.Count;i++)
            {
                var stick=sticks[i];
                if(stick==null || !stick.enabled)continue;
                if(Instance!=Guid.Empty){
                    if(stick.deviceInstanceGuid!=Instance)continue;
                }else if(stick.hardwareTypeGuid!=Guid.Empty ? stick.hardwareTypeGuid!=modelId : ModelOf(stick)!=Model)continue;
                if(found!=null)return null;
                found=stick;
            }
            return found!=null && found.GetButtonIndexById(Element)>=0 ? found:null;
        }

        // Resolve identity across all connected devices first. A second,
        // unassigned stick of the same model must still make an anonymous
        // binding ambiguous. Only the pilot's own devices may fire an action.
        internal Joystick Assigned(IList<Joystick> pilot)
        {
            if(pilot==null || !ReInput.isReady)return null;
            var device=Match(ReInput.controllers.Joysticks);
            return device!=null && pilot.Contains(device)?device:null;
        }

        internal static ControllerButton Capture(IList<Joystick> sticks,out string issue)
        {
            issue=null;
            if(sticks==null)return null;
            ControllerButton captured=null;
            for(int i=0;i<sticks.Count;++i)
            {
                var stick=sticks[i];
                if(stick==null || !stick.enabled || !stick.GetAnyButtonDown())continue;
                var ids=stick.ButtonElementIdentifiers;
                for(int j=0;j<ids.Count;j++)
                {
                    var button=ids[j];
                    if(!stick.GetButtonDownById(button.id))continue;
                    string name=string.IsNullOrEmpty(button.name)?"Button "+(j+1):button.name;
                    var binding=new ControllerButton(stick.deviceInstanceGuid,ModelOf(stick),button.id,
                        Short(stick.name,72),Short(name,60));
                    if(string.IsNullOrEmpty(binding.Model) || binding.Match(sticks)!=stick){
                        issue="These devices have no distinct ID. Connect just the one you want to use.";
                        return null;
                    }
                    if(captured!=null){
                        issue="More than one button was pressed. Select the slot again and press one button.";
                        return null;
                    }
                    captured=binding;
                }
            }
            return captured;
        }

        private static string Pack(string value){return Convert.ToBase64String(Encoding.UTF8.GetBytes(value));}
        private static string Unpack(string value){return Encoding.UTF8.GetString(Convert.FromBase64String(value));}

        internal string Save()
        {
            return "1|"+Instance.ToString("N")+"|"+Pack(Model)+"|"+Element.ToString(CultureInfo.InvariantCulture)+
                "|"+Pack(Device)+"|"+Pack(Label);
        }
        internal static ControllerButton Read(string text)
        {
            if(string.IsNullOrEmpty(text) || text.Length>4096)return null;
            var p=text.Split('|');
            Guid id;
            int element;
            if(p.Length!=6 || p[0]!="1" || !Guid.TryParseExact(p[1],"N",out id) ||
                !int.TryParse(p[3],NumberStyles.None,CultureInfo.InvariantCulture,out element))return null;
            try
            {
                string model=Unpack(p[2]);
                if(string.IsNullOrEmpty(model))return null;
                return new ControllerButton(id,model,element,Short(Unpack(p[4]),72),Short(Unpack(p[5]),60));
            }
            catch(FormatException){return null;}
        }
    }
}
