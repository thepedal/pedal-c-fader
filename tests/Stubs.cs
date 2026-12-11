using System; using System.Collections.Generic;
namespace Buzz.MachineInterface {
  public interface IBuzzMachine {}
  public enum WorkModes { WM_NOIO=0, WM_READ=1, WM_WRITE=2, WM_READWRITE=3 }
  public struct Sample { public float L, R; }
  public class MasterInfo { public int SamplesPerTick = 5512; public int SamplesPerSec = 44100; }
  public interface IBuzzMachineHost { BuzzGUI.Interfaces.IMachine Machine {get;} MasterInfo MasterInfo {get;} int InputChannelCount {get;set;} int OutputChannelCount{get;set;} }
  [AttributeUsage(AttributeTargets.Class)] public class MachineDecl : Attribute { public string Name{get;set;} public string ShortName{get;set;} public string Author{get;set;} public int InputCount{get;set;} public int OutputCount{get;set;} public int MaxTracks{get;set;} }
  [AttributeUsage(AttributeTargets.Property|AttributeTargets.Method)] public class ParameterDecl : Attribute { public string Name{get;set;} public string Description{get;set;} public int MinValue{get;set;} public int MaxValue{get;set;} public object DefValue{get;set;} public string[] ValueDescriptions{get;set;} public bool IsStateless{get;set;} }
}
namespace BuzzGUI.Interfaces {
  public interface IMachine {}
  public interface IParameter { string Name {get;} }
  public interface IMenuItem {}
  public interface ISong { event Action<IMachine> MachineAdded; event Action<IMachine> MachineRemoved; }
  public interface IBuzz { ISong Song {get;} }
}
namespace BuzzGUI.Common {
  using BuzzGUI.Interfaces;
  public static class Global { public static IBuzz Buzz {get;set;} }
  public class MenuItemVM : IMenuItem { public string Text{get;set;} public System.Windows.Input.ICommand Command{get;set;} }
  public class SimpleCommand : System.Windows.Input.ICommand { public Predicate<object> CanExecuteDelegate{get;set;} public Action<object> ExecuteDelegate{get;set;} public event EventHandler CanExecuteChanged{add{}remove{}} public bool CanExecute(object p)=>true; public void Execute(object p){} }
}
namespace System.Windows { public static class MessageBox { public static void Show(string a, string b){} } }
