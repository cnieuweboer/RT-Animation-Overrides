using System;using System.IO;using System.Collections.Generic;using System.Reflection;using System.Linq;using HarmonyLib;
using Manager=Kingmaker.Visual.Animation.Kingmaker.UnitAnimationManager;
using Kind=Kingmaker.Visual.Animation.Kingmaker.UnitAnimationType;
using Mode=Kingmaker.GameModes.GameModeType;
using Kingmaker.Visual.Animation;
using Kingmaker.Visual.Animation.Actions;
using Kingmaker.Visual.Animation.Kingmaker.Actions;
using UnitHandle=Kingmaker.Visual.Animation.Kingmaker.UnitAnimationActionHandle;
class Test {
 static T Blank<T>() where T:class{
    return (T)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(T));
 }
 static void SceneChecks(Type main){
    var flags=BindingFlags.NonPublic|BindingFlags.Static;
    var allow=(Func<Mode,bool>)Delegate.CreateDelegate(typeof(Func<Mode,bool>),main.GetMethod("SupportsMode",flags));
    foreach(var mode in new[]{Mode.Default,Mode.Pause,Mode.Dialog,Mode.Cutscene})
       if(!allow(mode))throw new Exception("missing mode");
    foreach(var mode in new[]{Mode.GlobalMap,Mode.CutsceneGlobalMap,Mode.SpaceCombat,Mode.CutsceneProcessionalMap})
       if(allow(mode))throw new Exception("unrelated mode");
    var yields=(Func<Manager,Mode,bool>)Delegate.CreateDelegate(typeof(Func<Manager,Mode,bool>),main.GetMethod("YieldToGame",flags));
    var manager=Blank<Manager>();
    var actions=new List<AnimationActionHandle>();
    AccessTools.Field(typeof(Manager),"m_ActiveActions").SetValue(manager,actions);
    var clips=new List<AnimationBase>();
    AccessTools.Field(typeof(Manager),"m_ActiveAnimations").SetValue(manager,clips);
    var loco=Blank<UnitHandle>();
    AccessTools.Field(typeof(Manager),"m_LocoMotionHandle").SetValue(manager,loco);
    var action=AccessTools.Field(typeof(AnimationActionHandle),"<Action>k__BackingField");
    action.SetValue(loco,Blank<WarhammerUnitAnimationActionLocoMotionHuman>());
    actions.Add(loco);
    foreach(var mode in new[]{Mode.Dialog,Mode.Cutscene}){
       if(yields(manager,mode))throw new Exception("ordinary locomotion blocked");
       foreach(var gesture in new AnimationActionBase[]{Blank<UnitAnimationActionDialog>(),Blank<UnitAnimationActionClip>(),Blank<UnitAnimationActionVariantIdle>()}){
          var other=Blank<UnitHandle>();
          action.SetValue(other,gesture);
          actions.Add(other);
          if(!yields(manager,mode))throw new Exception("missed scripted animation");
          actions.Remove(other);
          if(gesture is UnitAnimationActionClip||gesture is UnitAnimationActionDialog){
             var clip=Blank<AnimationBlend>();
             AccessTools.Field(typeof(AnimationBase),"<Handle>k__BackingField").SetValue(clip,other);
             var weight=AccessTools.Field(typeof(AnimationBlend),"m_Weight");
             weight.SetValue(clip,0.2f);
             clips.Add(clip);
             if(!yields(manager,mode))throw new Exception("interrupted gesture fade");
             weight.SetValue(clip,0f);
             if(yields(manager,mode))throw new Exception("blocked after fade");
             clips.Clear();
          }
          if(yields(manager,mode))throw new Exception("failed to resume");
       }
    }
    Console.WriteLine("Dialogue, cutscene, map exclusions, speaker gestures, clip priority, fade and resumption passed.");
 }
 static int Main(string[] args){
  AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{var n=new AssemblyName(e.Name).Name+".dll";var f=args.Select(x=>Path.Combine(x,n)).FirstOrDefault(File.Exists);return f==null?null:Assembly.LoadFrom(f);};
  try{Run(Directory.GetParent(args[1]).Parent.Parent.FullName);return 0;}catch(Exception e){Console.WriteLine(e);return 1;}
 }
 static void Run(string root){
  var main=typeof(ChordaAnimations.Main);
  SceneChecks(main);
  var mask=(Func<string,bool>)Delegate.CreateDelegate(typeof(Func<string,bool>),main.GetMethod("HoldingArm",BindingFlags.Static|BindingFlags.NonPublic));
  var run=(Func<string,bool>)Delegate.CreateDelegate(typeof(Func<string,bool>),main.GetMethod("CassiaRun",BindingFlags.Static|BindingFlags.NonPublic));
  foreach(var suffix in new[]{"3,144_In","6","1,7_Out"})
    if(!run("Cassia_1H_Freehands_MHA_LoMo_Run_Noncombat_speed_"+suffix))throw new Exception("run clip");
  if(run("Cassia_1H_Freehands_MHA_LoMo_Walk_Noncombat_speed_1,346_In")||run("Human_Run_Noncombat_speed_6"))throw new Exception("unrelated clip");
  var hold=(Func<float,bool,bool,bool,bool,float,bool>)Delegate.CreateDelegate(typeof(Func<float,bool,bool,bool,bool,float,bool>),main.GetMethod("HoldStop",BindingFlags.Static|BindingFlags.NonPublic));
  if(!hold(.9f,true,false,true,false,1)||!hold(.8f,false,true,true,false,1)||
     !hold(.7f,false,false,false,false,0)||!hold(.6f,false,false,true,false,.2f)||
     hold(.5f,false,false,true,false,1)||hold(.4f,false,true,false,true,1)||
     hold(0,true,false,false,false,0))throw new Exception("stop handoff");
  Console.WriteLine("Lean, moving idle, clip gap, fade, settled idle, walk and expiry passed.");
  var bundle=Path.Combine(root,"Warhammer 40,000 Dark Heresy Playtest","Bundles","characters.animations");
  var priv=BindingFlags.NonPublic|BindingFlags.Static;
  var resolve=(Func<string,string,string>)Delegate.CreateDelegate(typeof(Func<string,string,string>),main.GetMethod("Folder",priv));
  string expected=Path.GetDirectoryName(Path.GetDirectoryName(bundle));
  var game=Path.Combine(root,"Warhammer 40,000 Rogue Trader","WH40KRT_Data");
  if(resolve(game,"")!=expected||resolve("wrong","  \""+expected+"\" ")!=expected)throw new Exception("detection");
  var load=main.GetMethod("ReadLibrary",priv);
  string temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
  try{
    if(resolve(game,temp)!=temp)throw new Exception("custom priority");
    try{load.Invoke(null,new object[]{temp});throw new Exception("missing accepted");}
    catch(TargetInvocationException ex){if(!(ex.InnerException is FileNotFoundException))throw;}
    Directory.CreateDirectory(Path.Combine(temp,"Bundles"));
    File.WriteAllText(Path.Combine(temp,"Bundles","characters.animations"),"test");
    try{load.Invoke(null,new object[]{temp});throw new Exception("mismatch accepted");}
    catch(TargetInvocationException ex){if(!(ex.InnerException is InvalidDataException))throw;}
  }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
  var lib=(Array)load.Invoke(null,new object[]{expected});
  int clipIndex=0;
  foreach(object original in lib){
    var clone=original.GetType().GetMethod("ForActor",BindingFlags.NonPublic|BindingFlags.Instance);
    var values=original.GetType().GetField("value",BindingFlags.NonPublic|BindingFlags.Instance);
    var firstActor=clone.Invoke(original,null);
    var secondActor=clone.Invoke(original,null);
    var source=(float[])values.GetValue(original);
    var one=(float[])values.GetValue(firstActor);
    var two=(float[])values.GetValue(secondActor);
    if(ReferenceEquals(one,two)||ReferenceEquals(one,source)||ReferenceEquals(two,source))throw new Exception("shared sample");
    if(!one.SequenceEqual(source)||!two.SequenceEqual(source))throw new Exception("Clip "+clipIndex+" lost "+source.Where((v,i)=>v!=one[i]).Count()+" initial pose values during character setup");
    var sample=original.GetType().GetMethod("Sample",BindingFlags.NonPublic|BindingFlags.Instance);
    var duration=(float)original.GetType().GetField("duration",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(original);
    var baseline=(float[])two.Clone();
    for(int k=0;k<=640;k++){
       object[] phase={duration*k/640f};
       sample.Invoke(original,phase);
       sample.Invoke(firstActor,phase);
       if(!source.SequenceEqual(one)||!two.SequenceEqual(baseline))throw new Exception("per-character pose mismatch");
    }
    clipIndex++;
  }
  var host=Assembly.LoadFrom("../build/CassiaWalkDirect/CassiaWalkDirect.dll").GetType("CassiaWalkDirect.Main");
  var register=host.GetMethod("SetChordaProvider");
  var callback=Delegate.CreateDelegate(register.GetParameters()[0].ParameterType,main.GetMethod("BindActor",priv));
  register.Invoke(null,new object[]{callback});
  register.Invoke(null,new object[]{null});
  Console.WriteLine("Auto, custom priority, missing, invalid, valid, isolated poses and base registration passed.");
  var assembly=typeof(ChordaAnimations.Main).Assembly;
  var t=assembly.GetType("ChordaAnimations.Pose",true);
  var step=typeof(ChordaAnimations.Main).GetMethod("StepTime",BindingFlags.Static|BindingFlags.NonPublic);
  Func<float,float,float> advance=(p,dist)=>(float)step.Invoke(null,new object[]{p,dist,1.4666667f});
  if(Math.Abs(advance(0,0.66f)-0.7333333f)>0.0001f||Math.Abs(advance(1.4f,0.15f)-0.1f)>0.0001f||advance(0.7f,0)!=0.7f||advance(0.4f,3)!=0.4f)throw new Exception("stride");
  Console.WriteLine("Distance scaling, wrap, stop and teleport checks passed");
  var support=(Func<float,float>)Delegate.CreateDelegate(typeof(Func<float,float>),typeof(ChordaAnimations.Main).GetMethod("RightSupport",BindingFlags.Static|BindingFlags.NonPublic));
  var shift=(Func<float,float,float,float,float>)Delegate.CreateDelegate(typeof(Func<float,float,float,float,float>),typeof(ChordaAnimations.Main).GetMethod("Shift",BindingFlags.Static|BindingFlags.NonPublic));
  if(support(0)!=0||support(1)!=0||support(0.5f)!=1||shift(1,1,1,0)!=0||shift(1,0,0,1)>0.0851f)throw new Exception("grounding bounds");
  for(int n=0;n<=440;n++){
     float phase=n/440f,s=support(phase);
     if(!(s>=0&&s<=1)||(n<=165&&s!=0)||(n>=185&&n<=395&&s!=1)||(n>=415&&s!=0))throw new Exception("contact "+n);
     foreach(float offset in new[]{-0.05f,-0.01f,0f,0.01f,0.05f}){
        float l=0.094f+offset+(s==1?0.12f:0),r=0.094f+offset+(s==0?0.12f:0);
        float adj=shift(0.094f-l,0.094f-r,s,1);
        if(Math.Abs(adj+offset)>0.00001f)throw new Exception("foot height");
     }
  }
  Console.WriteLine("441 contact phases, swing clearance, fade and correction cap passed.");
  var hook=AccessTools.DeclaredMethod(typeof(Manager),"ExecuteIfIdle",new[]{typeof(Kind)});
  var h=new Harmony("offline.localtimed");
  h.Patch(hook,prefix:new HarmonyMethod(typeof(ChordaAnimations.Main),"Intercept"));
  Console.WriteLine("Patched "+hook);var flags=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;for(int nClip=0;nClip<5;nClip++){var pose=Activator.CreateInstance(t,flags,null,new object[]{bundle,nClip},null);pose=t.GetMethod("ForActor",flags).Invoke(pose,null);var joints=(Dictionary<uint,int>)t.GetField("joints",flags).GetValue(pose);var duration=(float)t.GetField("duration",flags).GetValue(pose);
  {
    // Build the expected human joint names without distributing rig dumps.
    var paths=new List<string>();
    string trunk="Position/Pelvis";
    paths.Add(trunk);
    foreach(var bone in new[]{"Spine_1","Spine_2","Spine_3"})paths.Add(trunk+="/"+bone);
    paths.Add(trunk+"/Neck");paths.Add(trunk+"/Neck/Head");
    foreach(var side in new[]{"L_","R_"}){
       string hand=trunk;
       foreach(var bone in new[]{"Clavicle","Up_arm","ForeArm","Hand"})paths.Add(hand+="/"+side+bone);
       for(int finger=1;finger<=3;finger++){
          string digit=hand+"/"+side+"Toe_"+finger+"_01";
          paths.Add(digit);paths.Add(digit+"/"+side+"Toe_"+finger+"_02");
       }
       string leg="Position/Pelvis/"+side+"Pre_Up_Leg";
       paths.Add(leg);paths.Add(leg+="/"+side+"Up_leg");
       paths.Add(leg+"/"+side+"leg");paths.Add(leg+"/"+side+"leg/"+side+"foot");
       foreach(var face in new[]{"Front","Back"}){
          string skirt=leg+"/"+side+"Sceart_____"+face+"_00";
          paths.Add(skirt);
          paths.Add(skirt+="/"+side+"Sceart_"+face+"_01");
          paths.Add(skirt+"/"+side+"Sceart_"+(face=="Front"?"Font":face)+"_02");
       }
    }
    var indices=new HashSet<int>();
    int arm=0;foreach(string row in paths){string path=row.Split(new char[]{'|'})[0];int i;if((!path.Contains("_Toe_")||path.Contains("_Hand/"))&&(bool)t.GetMethod("Body",flags).Invoke(null,new object[]{Path.GetFileName(path)})&&joints.TryGetValue((uint)t.GetMethod("PathId",flags).Invoke(null,new object[]{path}),out i)){
      indices.Add(i);
      if(mask(path)){
         if(!Path.GetFileName(path).StartsWith("R_")||path.Contains("Leg"))throw new Exception(path);
         arm++;
      }
    }}
    if(arm!=10)throw new Exception("right arm mask "+arm);
    Console.WriteLine("Human clip "+nClip+" seconds "+duration+" joints "+indices.Count);
    if(indices.Count!=34)throw new Exception("incomplete rig");
    var positions=new Dictionary<int,float[]>();var rotations=new HashSet<int>();double maxOffset=0;
    if(nClip==4){
      foreach(var row in paths){
         var fields=row.Split(new char[]{'|'});
         object[] a={fields[0],0,0};
         if(!(bool)t.GetMethod("Skirt",flags).Invoke(pose,a))continue;
         int q=(int)a[1],p=(int)a[2];
         rotations.Add(q);indices.Add(q);
         if(p>=0)positions[p]=new float[3];
      }
      Console.WriteLine("Skirt rotations "+rotations.Count+" positions "+positions.Count);
      if(rotations.Count!=8||positions.Count!=3)throw new Exception("incomplete skirt");
    }
    int socket=(int)t.GetField("socketRotation",flags).GetValue(pose);indices.Add(socket);var change=new float[900];float[] first=new float[900];float peak=0,loop=0,delta=0;
    for(int k=0;k<=640;k++){
       t.GetMethod("Sample",flags).Invoke(pose,new object[]{duration*k/640});
       var f=(float[])t.GetField("value",flags).GetValue(pose);
       if(k==0){int slot=(int)t.GetField("gripIndex",flags).GetValue(pose);if(slot<0||Math.Abs(f[slot+2]-(nClip==4?0.01073166f:0.09867036f))>0.00001f)throw new Exception("socket pos");f.CopyTo(first,0);}
       foreach(var kv in positions){
          double sq=0;
          for(int c=0;c<3;c++){
             int j=kv.Key+c;
             if(k==0)kv.Value[c]=f[j];
             sq+=Math.Pow(f[j]-kv.Value[c],2);
             change[kv.Key]=Math.Max(change[kv.Key],Math.Abs(f[j]-first[j]));
             if(k==640&&Math.Abs(f[j]-first[j])>0.001f)throw new Exception("position seam");
          }
          maxOffset=Math.Max(maxOffset,Math.Sqrt(sq));
       }
       foreach(int i in indices){
          float n=0;
          for(int j=i;j<i+4;j++){n+=f[j]*f[j];change[i]=Math.Max(change[i],Math.Abs(f[j]-first[j]));delta=Math.Max(delta,Math.Abs(f[j]-first[j]));if(k==640)loop=Math.Max(loop,Math.Abs(f[j]-first[j]));}
          peak=Math.Max(peak,Math.Abs(n-1));
       }
    }
    if(nClip==4){
       Console.WriteLine("Max skirt position difference from first sample "+maxOffset);
       if(!(maxOffset<0.15)||positions.Keys.Any(x=>change[x]<0.001f)||rotations.Any(x=>change[x]<0.001f))throw new Exception("skirt curves");
    }
    Console.WriteLine("peak norm error "+peak+" motion "+delta+" loop "+loop+" socket change "+change[socket]);
    if(!(peak<0.03f&&delta>0.001f&&((nClip!=0&&nClip!=4)||loop<0.02f)&&(nClip!=3||change[socket]>0.001f)))throw new Exception("sample mismatch");
  }
 }
}






}
