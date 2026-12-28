using HarmonyLib;using Manager=Kingmaker.Visual.Animation.Kingmaker.UnitAnimationManager;using Kind=Kingmaker.Visual.Animation.Kingmaker.UnitAnimationType;using UnityEngine;using Kingmaker.BundlesLoading;using Kingmaker;using UnityModManagerNet;using System.Collections.Generic;using Kingmaker.Visual.Animation.Kingmaker.Actions;using System;using System.IO;using System.Text;using Kingmaker.GameModes;
using Kingmaker.EntitySystem.Entities;

using ActionBase=Kingmaker.Visual.Animation.Actions.AnimationActionBase;
namespace ChordaAnimations { internal static class Reader {
 static int BE(BinaryReader r,int n){int v=0;while(n-->0)v=v*256+r.ReadByte();return v;}
 static int Len(byte[] b,ref int i,int n){if(n==15){int x;do{x=b[i++];n+=x;}while(x==255);}return n;}
 static byte[] D(byte[] b,int size){var o=new byte[size];int i=0,j=0;while(i<b.Length){int t=b[i++],n=Len(b,ref i,t>>4);Buffer.BlockCopy(b,i,o,j,n);i+=n;j+=n;if(i==b.Length)break;int d=b[i]+256*b[i+1];i+=2;n=Len(b,ref i,t&15)+4;while(n-->0){o[j]=o[j-d];j++;}}if(j!=size)throw new Exception();return o;}
 static void Z(BinaryReader r){while(r.ReadByte()!=0){}}
 static void Align(BinaryReader r){r.BaseStream.Position=(r.BaseStream.Position+15)&~15L;}
 public static byte[] Read(string file,int begin,int sizeBytes){using(var r=new BinaryReader(File.OpenRead(file))){if(r.BaseStream.Length!=307633282)throw new InvalidDataException("Expected Dark Heresy playtest 0.4.0.768");Z(r);BE(r,4);Z(r);Z(r);BE(r,8);int c=BE(r,4),u=BE(r,4),f=BE(r,4);Align(r);long p=r.BaseStream.Position;if((f&128)!=0)r.BaseStream.Position=r.BaseStream.Length-c;var meta=r.ReadBytes(c);if((f&128)!=0)r.BaseStream.Position=p;if((f&512)!=0)Align(r);var h=new BinaryReader(new MemoryStream((f&63)==0?meta:D(meta,u)));h.ReadBytes(16);int count=BE(h,4);
 // Read only overlapping blocks of the installed playtest. No asset export.
 
 var window=new byte[sizeBytes];int offset=0;
 for(int k=0;k<count;k++){
    int size=BE(h,4),packed=BE(h,4),codec=BE(h,2)&63;
    if(offset+size<=begin)r.BaseStream.Position+=packed;
    else {
       var data=r.ReadBytes(packed);
       if(codec==2||codec==3)data=D(data,size);
       else if(codec!=0)throw new InvalidDataException("Unknown compression");
       int from=Math.Max(offset,begin),to=Math.Min(offset+size,begin+window.Length);
       Buffer.BlockCopy(data,from-offset,window,from-begin,to-from);
       if(to==begin+window.Length)return window;
    }
    offset+=size;
 }
 throw new EndOfStreamException();
 }}
}
internal sealed class Pose {
 static readonly int[] starts={171228848,18691040,303413488,94728432,323937296};
 static readonly int[] lengths={40640,76424,67560,53360,108696};
 static readonly int[] words={5289,14213,11997,8447,22832};
 internal const string Socket="Position/Pelvis/Spine_1/Spine_2/Spine_3/R_Clavicle/R_Up_arm/R_ForeArm/R_Hand/R_WeaponBone";
 internal readonly Dictionary<uint,int> skirtPositions=new Dictionary<uint,int>();
 internal bool Skirt(string path,out int rotation,out int translation){
    rotation=translation=-1;
    if(path.IndexOf("_Sceart_",StringComparison.Ordinal)<0)return false;
    uint id=PathId(path);
    if(!joints.TryGetValue(id,out rotation)||rotation+4>curves.Length)return false;
    if(!skirtPositions.TryGetValue(id,out translation))translation=-1;
    return true;
 }
 internal int socketRotation;
 internal int gripIndex=-1;
 internal readonly Dictionary<uint,int> joints=new Dictionary<uint,int>();
 internal Pose ForActor(){
    var copy=(Pose)MemberwiseClone();
    // Sample updates only animated channels. Keep the constant joint rotations
    // and holder position that the loader populated alongside them.
    copy.value=(float[])value.Clone();
    return copy;
 }
 internal float[] value=new float[900];
 internal readonly float duration;
 struct Key { public float time,a,b,c,d; }
 readonly List<Key>[] curves;
 static void Require(bool ok){if(!ok)throw new InvalidDataException("Unrecognized local animation layout");}
 internal Pose(string file,int which){
    string name="Human_Female_Ambient_Unique_Charaters_Chorda_"+(which==4?"Walk_Loop_speed_0,9":which==0?"Idle_Loop":"VariantIdle_v"+which)+"_decorator";
    var data=Reader.Read(file,starts[which],lengths[which]);
    Require(BitConverter.ToInt32(data,0)==name.Length && Encoding.UTF8.GetString(data,4,name.Length)==name);
    bool walk=which==4;
    int first=walk?1412:which==0?1400:1408;
    int countBindings=walk?226:252,total=walk?806:900;
    int end=first+4*words[which],constant=end+28,bindings=data.Length-12-countBindings*28;
    int streamCount=walk?234:which==0?166:146;
    Require(BitConverter.ToInt32(data,first-4)==words[which] && BitConverter.ToInt32(data,end)==streamCount &&
      BitConverter.ToInt32(data,end+8)==0 && BitConverter.ToInt32(data,end+24)==total-streamCount && BitConverter.ToInt32(data,bindings-4)==countBindings);
    duration=BitConverter.ToSingle(data,constant+(total-streamCount)*4+4);
    Require(duration>1&&duration<9);
    curves=new List<Key>[streamCount];
    var r=new BinaryReader(new MemoryStream(data));
    for(int i=0;i<streamCount;i++)curves[i]=new List<Key>();
    r.BaseStream.Position=first;
    while(r.BaseStream.Position<end){
      float t=r.ReadSingle();int count=r.ReadInt32();Require(count>=0&&count<=streamCount);
      for(int j=0;j<count;j++){
        int id=r.ReadInt32();var k=new Key{time=t,a=r.ReadSingle(),b=r.ReadSingle(),c=r.ReadSingle(),d=r.ReadSingle()};
        Require(id>=0&&id<streamCount);
        if(t>=0)curves[id].Add(k);
      }
    }
    Require(r.BaseStream.Position==end);
    if(walk)Require(BitConverter.ToUInt32(data,bindings)==PathId("Position/Pelvis")&&BitConverter.ToInt32(data,bindings+4)==1);
    int index=0;
    for(int p=bindings;p<bindings+countBindings*28;p+=28){
      int type=BitConverter.ToInt32(data,p+4);Require(type>=1&&type<=3);
      uint path=BitConverter.ToUInt32(data,p);
      if(walk&&type==1&&index>=6&&index+3<=streamCount)skirtPositions.Add(path,index);
      if(type==1&&path==PathId(Socket)){
        Require(index>=streamCount&&index+3<=total);
        gripIndex=index;
        Buffer.BlockCopy(data,constant+(index-streamCount)*4,value,index*4,12);
      }
      if(type==2){
        joints.Add(path,index);
        if(index>=streamCount)Buffer.BlockCopy(data,constant+(index-streamCount)*4,value,index*4,16);
      }
      index+=type==2?4:3;
    }
    Require(index==total&&gripIndex>=0);
    socketRotation=joints[PathId(Socket)];
    for(int j=0;j<streamCount;j++)Require(curves[j].Count>0&&curves[j][0].time==0);
 }
 internal Quaternion Rotation(int i){
    return new Quaternion(value[i],value[i+1],value[i+2],value[i+3]).normalized;
 }
 internal void Sample(float t){
    for(int j=0;j<curves.Length;j++){
       var list=curves[j];int low=0,high=list.Count;
       while(high-low>1){int mid=(low+high)/2;if(list[mid].time<=t)low=mid;else high=mid;}
       var k=list[low];float x=t-k.time;value[j]=((k.a*x+k.b)*x+k.c)*x+k.d;
    }
 }
 internal static uint PathId(string path){
    uint v=uint.MaxValue;
    foreach(byte b in Encoding.UTF8.GetBytes(path)){v^=b;for(int j=0;j<8;j++)v=(v>>1)^((v&1)==0?0:0xedb88320u);}
    return ~v;
 }
 internal static bool Body(string n){
    switch(n){
      case "Pelvis":case "Spine_1":case "Spine_2":case "Spine_3":case "Neck":case "Head":return true;
    }
    if(!n.StartsWith("L_")&&!n.StartsWith("R_"))return false;
    switch(n.Substring(2)){
      case "Toe_1_01":case "Toe_1_02":case "Toe_2_01":case "Toe_2_02":case "Toe_3_01":case "Toe_3_02":
      case "Clavicle":case "Up_arm":case "ForeArm":case "Hand":case "Pre_Up_Leg":case "Up_leg":case "leg":case "foot":return true;
    }
    return false;
 }
}
public sealed class Settings:UnityModManager.ModSettings {
 public string Folder="";
 public override void Save(UnityModManager.ModEntry e){Save(this,e);}
}
public sealed class Main {
 static UnityModManager.ModEntry entry;
 static Settings settings;
 static string draft,status="Waiting to check the installation.",location="";
 static bool pending=true,on=true;
 static Pose[] library;
 static readonly Dictionary<Manager,Main> actors=new Dictionary<Manager,Main>();
 static Action<Action<Manager,BaseUnitEntity,int,AnimationClip>> register;
 static void BindActor(Manager manager,BaseUnitEntity unit,int mask,AnimationClip standing){
    Main old;
    if(actors.TryGetValue(manager,out old)){
       actors.Remove(manager);
       old.ReleaseProp();
    }
    if(mask==0||!manager||unit==null||library==null)return;
    var actor=new Main{owner=manager,unit=unit,mask=mask,standing=standing,poses=new Pose[5]};
    for(int i=0;i<5;i++)actor.poses[i]=library[i].ForActor();
    actor.pose=actor.poses[0];
    actors.Add(manager,actor);
 }
 static void Disconnect(){
    if(library!=null)register?.Invoke(null);
    foreach(var actor in actors.Values)actor.ReleaseProp();
    actors.Clear();library=null;
 }
 internal static string Folder(string game,string custom){
    string path=(custom??"").Trim().Trim(new char[]{'"'}).Trim();
    if(path.Length!=0){
       if(!Path.IsPathRooted(path)||path.Length<3||path[1]!=':'||(path[2]!='\\'&&path[2]!='/'))
          throw new ArgumentException("Enter a full local folder path, such as D:\\Games\\Dark Heresy.");
       return Path.GetFullPath(path);
    }
    string common=Path.GetFullPath(Path.Combine(game,"../.."));
    string playtest=Path.Combine(common,"Warhammer 40,000 Dark Heresy Playtest");
    string retail=Path.Combine(common,"Warhammer 40,000 Dark Heresy");
    return !Directory.Exists(playtest)&&Directory.Exists(retail)?retail:playtest;
 }
 internal static Pose[] ReadLibrary(string folder){
    var file=Path.Combine(folder,"Bundles","characters.animations");
    if(!File.Exists(file))throw new FileNotFoundException("Dark Heresy installation not found. Select the folder containing Bundles.");
    var data=new Pose[5];
    for(int i=0;i<data.Length;i++)data[i]=new Pose(file,i);
    return data;
 }
 static void Check(){
    pending=false;Disconnect();location="";
    try{
       var legacy=UnityModManager.FindMod("LocalIdleTest");
       if(legacy!=null&&legacy.Active){status="Disable LocalIdleTest first, then check again.";return;}
       var host=UnityModManager.FindMod("CassiaWalkDirect");
       var method=host?.Assembly?.GetType("CassiaWalkDirect.Main")?.GetMethod("SetChordaProvider");
       if(method==null){status="Animation Overrides 2.7.0 or later is required.";return;}
       register=(Action<Action<Manager,BaseUnitEntity,int,AnimationClip>>)Delegate.CreateDelegate(typeof(Action<Action<Manager,BaseUnitEntity,int,AnimationClip>>),method);
       location=Folder(Application.dataPath,settings.Folder);
       library=ReadLibrary(location);
       register(BindActor);
       status="Compatible Dark Heresy installation found. Select Chorda in Animation Overrides.";
    }catch(Exception ex){
       Disconnect();
       status=ex is InvalidDataException?"Unsupported Dark Heresy build. Expected Playtest 0.4.0.768.":ex.Message;
       entry.Logger.Log(status);
    }
 }
 static void Draw(UnityModManager.ModEntry mod){
    GUILayout.Label("Dark Heresy installation folder");
    draft=GUILayout.TextField(draft);
    GUILayout.Label("Leave empty to detect Dark Heresy in Rogue Trader's Steam library.");
    GUILayout.BeginHorizontal();
    if(GUILayout.Button("Apply and check")){
       settings.Folder=draft.Trim().Trim(new char[]{'"'}).Trim();draft=settings.Folder;
       settings.Save(mod);pending=true;status="Checking installation...";
    }
    if(GUILayout.Button("Clear path"))draft="";
    GUILayout.EndHorizontal();
    GUILayout.Label(status);
    if(location.Length>0)GUILayout.Label(location);
 }
 public static bool Load(UnityModManager.ModEntry mod){
    entry=mod;settings=UnityModManager.ModSettings.Load<Settings>(mod)??new Settings();
    draft=settings.Folder??"";
    var hook=AccessTools.DeclaredMethod(typeof(Manager),"ExecuteIfIdle",new[]{typeof(Kind)});
    if(hook==null)return false;
    new Harmony(mod.Info.Id).Patch(hook,prefix:new HarmonyMethod(typeof(Main),"Intercept"));
    mod.OnGUI=Draw;
    mod.OnToggle=(e,v)=>{on=v;pending=v;if(!v)Disconnect();return true;};
    mod.OnUpdate=(e,dt)=>{if(on&&pending)Check();};
    mod.OnLateUpdate=(e,dt)=>{
       if(!on||library==null)return;
       foreach(var actor in actors.Values){
          if(actor.failed)continue;
          try{actor.UpdateProp(actor.Tick(dt));}
          catch(Exception ex){actor.failed=true;actor.ReleaseProp();entry.Logger.Error(ex.ToString());}
       }
    };
    return true;
 }
 internal static bool SupportsMode(GameModeType mode){
    return mode==GameModeType.Default||mode==GameModeType.Pause||
           mode==GameModeType.Dialog||mode==GameModeType.Cutscene;
 }
 internal static bool Scripted(ActionBase action){
    // A masked dialogue gesture may be additive. A cutscene clip can have no
    // specific unit animation type, so identify both by their action classes.
    return action is UnitAnimationActionDialog||action is UnitAnimationActionClip;
 }
 static bool YieldToGame(Manager manager,GameModeType mode){
    var locomotion=manager.LocoMotionHandle;
    bool scene=mode==GameModeType.Dialog||mode==GameModeType.Cutscene;
    var actions=manager.ActiveActions;
    for(int i=0;i<actions.Count;i++){
       var h=actions[i];
       if(h==null||h==locomotion||h.IsFinished)continue;
       if(Scripted(h.Action)||h.Action is UnitAnimationActionVariantIdle)return true;
       if(scene&&h.IsStarted&&!h.IsReleased&&(!h.IsAdditive||h.IsExclusive))return true;
    }
    // Released gestures can keep influencing the pose while blending out.
    var clips=manager.ActiveAnimations;
    for(int i=0;i<clips.Count;i++){
       var clip=clips[i];
       var h=clip?.Handle;
       if(h!=null&&h!=locomotion&&Scripted(h.Action)&&clip.GetWeight()>0.001f)return true;
    }
    return false;
 }
 static bool Intercept(Manager __instance,Kind __0){
    Main actor;
    if(__0!=Kind.VariantIdle||!on||!actors.TryGetValue(__instance,out actor)||actor.failed||
       (actor.mask&8)==0||actor.ready!=__instance||__instance.IsInCombat||__instance.IsInDollRoom||
       __instance.IsInExclusiveState||!__instance.CanRunIdleAction())return true;
    if(!Game.HasInstance)return true;
    var mode=Game.Instance.CurrentMode;
    if(!SupportsMode(mode)||YieldToGame(__instance,mode))return true;
    if(actor.playing==0){
       actor.playing=actor.nextVariant;
       actor.nextVariant=actor.playing%3+1;
       actor.elapsed=0;
    }
    return false;
 }
 BaseUnitEntity unit;
 Manager owner,ready;
 AnimationClip standing;
 int mask,playing,nextVariant=1;
 float elapsed;
 Pose pose;
 Pose[] poses;
 bool failed,logged;

 void StopTimed(){ready=null;playing=0;elapsed=0;}
  float time,blend,walkTime,walkMix;
 bool tracking,walkLogged;
 Vector3 lastPosition;
 AnimationClip checkedClip;
 bool walkClip,idleClip,runClip,runLogged;
 float runMix,stopWindow;
 // A stop can report idle before movement clears, or briefly lose its clip.
 // Only bridge a recent Cassia run, never an unrelated walk or combat action.
 internal static bool HoldStop(float remaining,bool stopping,bool moving,bool idle,bool walk,float weight){
    if(remaining<=0)return false;
    if(stopping)return true;
    if(walk)return false;
    return !idle||moving||weight<0.98f;
 }
 internal static bool CassiaRun(string name){
    const string prefix="Cassia_1H_Freehands_MHA_LoMo_Run_Noncombat_speed_";
    return name==prefix+"3,144_In"||name==prefix+"6"||name==prefix+"1,7_Out";
 }
 internal static bool HoldingArm(string path){
    return path.StartsWith("Position/Pelvis/Spine_1/Spine_2/Spine_3/R_Clavicle/",StringComparison.Ordinal)
       ||path=="Position/Pelvis/Spine_1/Spine_2/Spine_3/R_Clavicle";
 }
 sealed class SkirtJoint {
    internal Transform bone;
    internal int rotation,translation;
    Quaternion previousRotation,writtenRotation;
    Vector3 previousPosition,writtenPosition;
    bool applied;
    internal void Apply(Pose walk,float weight){
       if(!bone)return;
       var q=bone.localRotation;
       if(!applied||Mathf.Abs(Quaternion.Dot(q,writtenRotation))<0.9999999f)previousRotation=q;
       writtenRotation=Quaternion.Slerp(previousRotation,walk.Rotation(rotation),weight);
       bone.localRotation=writtenRotation;
       if(translation>=0){
          var p=bone.localPosition;
          if(!applied||p!=writtenPosition)previousPosition=p;
          var v=walk.value;
          var target=new Vector3(v[translation],v[translation+1],v[translation+2]);
          writtenPosition=Vector3.Lerp(previousPosition,target,weight);
          bone.localPosition=writtenPosition;
       }
       applied=true;
    }
    internal void Restore(){
       if(!applied)return;
       applied=false;
       if(!bone)return;
       // Leave any newer pose from the game alone.
       if(Mathf.Abs(Quaternion.Dot(bone.localRotation,writtenRotation))>=0.9999999f)bone.localRotation=previousRotation;
       if(translation>=0&&bone.localPosition==writtenPosition)bone.localPosition=previousPosition;
    }
 }
 readonly List<SkirtJoint> skirt=new List<SkirtJoint>(8);
 bool skirtActive;
 void RestoreSkirt(){
    if(!skirtActive)return;
    foreach(var item in skirt)item.Restore();
    skirtActive=false;
 }
 // Calibrated against the human rest pose. The right foot has mirrored axes.
 Transform hips,leftFoot,rightFoot,leftToe,rightToe;
 int leftToeIndex,rightToeIndex;
 internal static float SideShift(float authored,float left,float right,float support){
    // In pelvis-parent space the planted ankles cluster around +/-45 mm.
    // Correct only the residual slip, fading through double support.
    float error=(-0.045f-left)*(1-support)+(0.045f-right)*support-authored;
    return authored+Math.Max(-0.012f,Math.Min(0.012f,error));
 }
 void BendToe(Transform toe,int index,Pose walk,float weight){
    if(toe&&index>=0)toe.localRotation=Quaternion.Slerp(toe.localRotation,walk.Rotation(index),weight);
 }
 int ToeIndex(Pose walk,string side){
    int slot;
    return walk.joints.TryGetValue(Pose.PathId("Position/Pelvis/"+side+"_Pre_Up_Leg/"+side+"_Up_leg/"+side+"_leg/"+side+"_foot/"+side+"_toe"),out slot)?slot:-1;
 }
 Vector3 originalHip,adjustedHip;
 bool lifted,groundLogged;
 readonly Vector3 soleUp=new Vector3(-0.527f,0.842f,0.110f).normalized;
 void RestoreHip(){
    if(lifted&&hips&&hips.localPosition==adjustedHip)hips.localPosition=originalHip;
    lifted=false;
 }
 internal static float RightSupport(float phase){
    // 44 intervals at 30 Hz. Transfer weight during double support.
    float frame=44f*phase;
    float x=Math.Max(0f,Math.Min(1f,Math.Min((frame-16.5f)/2f,(41.5f-frame)/2f)));
    return x*x*(3f-2f*x);
 }
 internal static float Shift(float left,float right,float support,float weight){
    return Math.Max(-0.085f,Math.Min(0.085f,left+(right-left)*support))*weight;
 }
 float Plant(Transform foot,float sign,float groundY,float strength){
    var up=sign*soleUp;
    var ankle=foot.position;
    var normal=Vector3.up;
    // Use the same floor layers as AbstractUnitEntityView.GetViewPositionOnGround.
    // Ignore steep faces and floors too far from the unit's own ground anchor.
    var origin=new Vector3(ankle.x,groundY+0.20f,ankle.z);
    RaycastHit hit;
    if(Physics.Raycast(origin,Vector3.down,out hit,0.40f,2359553,QueryTriggerInteraction.Ignore)
       &&hit.normal.y>0.90f&&Mathf.Abs(hit.point.y-groundY)<0.085f){
       normal=hit.normal;
       groundY=hit.point.y;
    }
    var axis=foot.TransformVector(up);
    var tilt=Quaternion.FromToRotation(axis,normal);
    var current=foot.rotation;
    var target=Quaternion.RotateTowards(current,tilt*current,22f);
    foot.rotation=Quaternion.Slerp(current,target,strength);
    // The ankle is 94 mm above a flat sole in the unscaled RT human rig.
    return groundY+0.094f*axis.magnitude/normal.y-ankle.y;
 }
 // All four idle clips share one planted stance. Keep its midpoint fixed
 // relative to the rig so turning or moving the whole unit still works.
 internal static float IdleAxis(float authored,float relativeMid,float anchor){
    return authored+Math.Max(-0.006f,Math.Min(0.006f,anchor-relativeMid-authored));
 }
 internal static float IdleLift(float left,float right){
    // Favor the lower sole on flat floors, but limit the bias on stairs.
    return Math.Max(-0.085f,Math.Min(0.085f,(left+right)*0.5f+Math.Min(0.004f,Math.Abs(left-right)*0.5f)));
 }
 int idleLeftToe,idleRightToe;
 bool idleGroundLogged;
 void GroundIdle(float groundY,float weight,Pose variant,float mix){
    if(!hips||!leftFoot||!rightFoot||weight<=0)return;
    // The same neutral toe pose is used in each idle.
    BendToe(leftToe,idleLeftToe,pose,weight);
    BendToe(rightToe,idleRightToe,pose,weight);
    var frame=hips.parent;
    var mid=frame.InverseTransformPoint((leftFoot.position+rightFoot.position)*0.5f)-originalHip;
    var lateral=Mathf.Lerp(pose.value[0],variant.value[0],mix);
    var forward=Mathf.Lerp(pose.value[2],variant.value[2],mix);
    var local=originalHip;
    local.y=Mathf.Lerp(local.y,IdleAxis(lateral,mid.y,0.005f),weight);
    local.z=Mathf.Lerp(local.z,IdleAxis(forward,mid.z,-0.003f),weight);
    hips.localPosition=local;
    adjustedHip=local;
    lifted=true;
    float l=Plant(leftFoot,1,groundY,weight),r=Plant(rightFoot,-1,groundY,weight);
    float lift=IdleLift(l,r)*weight;
    hips.position+=Vector3.up*lift;
    adjustedHip=hips.localPosition;
    if(!idleGroundLogged&&weight>=0.99f){
       entry.Logger.Log("Idle foot placement active. Initial pelvis correction "+(lift*1000f).ToString("F1")+" mm.");
       idleGroundLogged=true;
    }
 }
 void GroundWalk(float groundY,float weight,float phase){
    if(!hips||!leftFoot||!rightFoot||weight<=0)return;
    float support=RightSupport(phase);
    var walk=poses[4];
    BendToe(leftToe,leftToeIndex,walk,weight);
    BendToe(rightToe,rightToeIndex,walk,weight);
    // RT's pelvis parent maps DH lateral X to local Y. Replace, never add to,
    // the underlying walk's lateral translation. Leave forward motion alone.
    var frame=hips.parent;
    var start=hips.localPosition;
    float left=frame.InverseTransformPoint(leftFoot.position).y-start.y;
    float right=frame.InverseTransformPoint(rightFoot.position).y-start.y;
    float target=SideShift(walk.value[0],left,right,support);
    var shifted=start;
    shifted.y=Mathf.Lerp(start.y,target,weight);
    hips.localPosition=shifted;
    adjustedHip=shifted;
    lifted=true;
    float l=support<1?Plant(leftFoot,1,groundY,weight*(1-support)):0;
    float r=support>0?Plant(rightFoot,-1,groundY,weight*support):0;
    float shift=Shift(l,r,support,weight);
    hips.position=hips.position+Vector3.up*shift;
    adjustedHip=hips.localPosition;
    lifted=true;
    if(!groundLogged&&weight>0.99f){
       entry.Logger.Log("Walk foot placement active. Initial pelvis correction "+(shift*1000f).ToString("F1")+" mm.");
       groundLogged=true;
    }
 }
 void EndMotion(){
    RestoreHip();
    RestoreSkirt();
    StopTimed();tracking=false;stopWindow=runMix=walkMix=walkTime=blend=0;checkedClip=null;
 }
 internal static float StepTime(float phase,float distance,float duration){
    // The local loop covers 0.9 metres per second. Skip jumps after a teleport.
    return distance<0||distance>0.8f?phase:(phase+distance/0.9f)%duration;
 }
 Transform root;

 class Joint {internal Transform bone;internal int[] slots;internal bool gripFinger,holdingArm;internal Quaternion before=Quaternion.identity,after=Quaternion.identity;}
 readonly List<Joint> joints=new List<Joint>();
 void Bind(Transform t,string path){
    int i;
    int rotation,translation;
    if(poses[4].Skirt(path,out rotation,out translation))
       skirt.Add(new SkirtJoint{bone=t,rotation=rotation,translation=translation});
    if(t.name=="R_Hand"){right=t;socketPath=path+"/R_WeaponBone";}
    if(Pose.Body(t.name)&&(!t.name.Contains("_Toe_")||path.Contains("_Hand/"))&&pose.joints.TryGetValue(Pose.PathId(path),out i)){
       var item=new Joint{bone=t,slots=new int[5],holdingArm=HoldingArm(path),gripFinger=path.Contains("/R_Hand/R_Toe_")};
       uint key=Pose.PathId(path);
       for(int n=0;n<5;n++)item.slots[n]=poses[n].joints[key];
       // DH uses Y up in the pelvis parent. RT uses negative X.
       if(t.name=="Pelvis")item.before=Quaternion.AngleAxis(90f,Vector3.forward);
       if(t.name.EndsWith("_ForeArm")||t.name.EndsWith("_Hand")){
          // Match wrist direction in the forearm frame, undo at the wrist.
          bool left=t.name.StartsWith("L_");
          var hand=t.name.EndsWith("_Hand")?t:t.Find(left?"L_Hand":"R_Hand");
          if(!hand)throw new InvalidOperationException("No wrist transform");
          var v=hand.localPosition;
          var angle=(left?32.07f:179.54f)-Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg;
          if(t==hand)item.before=Quaternion.AngleAxis(-angle,Vector3.forward);
          else item.after=Quaternion.AngleAxis(angle,Vector3.forward);
       }
       joints.Add(item);
    }
    for(int j=0;j<t.childCount;j++){var child=t.GetChild(j);Bind(child,path+"/"+child.name);}
 }

 Transform right;
 string socketPath;
 GameObject holder;
 ParticleSystem smoke;
 bool propError;
 const string PrefabId="73dbcab7c44625b4bbf8716d4e029bdb";
 void ReleaseProp(){
    EndMotion();
    if(holder){holder.SetActive(false);UnityEngine.Object.Destroy(holder);}
    holder=null;right=null;smoke=null;propError=false;
 }
 void CreateProp(){
    var bundle=BundlesLoadService.Instance.RequestBundle("generic_objects_food_serving.worldart");
    var original=bundle?bundle.LoadAsset<GameObject>(PrefabId):null;
    if(!original||original.name!="lux_mouthpiece")throw new InvalidOperationException("Native mouthpiece unavailable");
    var source=original.transform.Find("Visual/lux_mouthpiece_!Visual");
    var fx=original.transform.Find("FX/fx_train_smoke_02(Clone)");
    if(!source||!fx)throw new InvalidOperationException("Missing native visual or FX");
    var mesh=source.GetComponent<MeshFilter>();
    var renderer=source.GetComponent<MeshRenderer>();
    if(!mesh||!mesh.sharedMesh||!renderer||!renderer.sharedMaterial)throw new InvalidOperationException("Missing mouthpiece mesh or material");
    int i;
    if(!pose.joints.TryGetValue(Pose.PathId(socketPath),out i))throw new InvalidOperationException("No right hand attachment rotation");
    var f=pose.value;
    var rotation=new Quaternion(f[i],f[i+1],f[i+2],f[i+3]).normalized;
    var finger1=right.Find("R_Toe_1_01/R_Toe_1_02");
    var finger2=right.Find("R_Toe_2_01/R_Toe_2_02");
    if(!finger1||!finger2)throw new InvalidOperationException("Missing grip joints");
    var knuckles=right.InverseTransformPoint((finger1.position+finger2.position)*0.5f);
    int slot=pose.gripIndex;
    if(slot<0)throw new InvalidOperationException("Missing grip position");
    var socket=new Vector3(f[slot],f[slot+1],f[slot+2]);
    // Shift off the knuckles toward the authored grip. Keep the RT pivot along the shaft.
    var offset=Vector3.ProjectOnPlane(socket-knuckles,rotation*Vector3.forward)*0.6f;
    var grip=knuckles+offset;
    holder=new GameObject("ChordaAnimations_Mouthpiece");
    holder.SetActive(false);
    holder.transform.SetParent(right,false);
    // Calibrated millimetres in the original holder axes.
    holder.transform.localPosition=grip+rotation*(new Vector3(-14f,10f,0f)*0.001f);
    holder.transform.localRotation=rotation;
    holder.layer=right.gameObject.layer;
    holder.AddComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;
    var visual=holder.AddComponent<MeshRenderer>();
    visual.sharedMaterials=renderer.sharedMaterials;
    visual.shadowCastingMode=renderer.shadowCastingMode;
    visual.receiveShadows=renderer.receiveShadows;
    var effect=UnityEngine.Object.Instantiate(fx.gameObject,holder.transform,false);
    // Exclude only the cloned smoke and its children from Tab and hover highlighting.
    if(!effect.GetComponent<Owlcat.Runtime.Visual.Highlighting.HighlighterBlockerHierarchy>())
       effect.AddComponent<Owlcat.Runtime.Visual.Highlighting.HighlighterBlockerHierarchy>();
    smoke=effect.GetComponentInChildren<ParticleSystem>(true);
    if(!smoke)throw new InvalidOperationException("Native smoke system missing");
    // Prevent the emitter destroying its own object between idle cycles.
    var main=smoke.main;
    main.stopAction=ParticleSystemStopAction.None;
    entry.Logger.Log("Native lux_mouthpiece and smoke bound to right hand at "+holder.transform.localPosition.ToString("F4")+" shift "+offset.ToString("F4"));
 }
 void UpdateProp(bool visible){
    if(propError)return;
    try{
       if(!visible){
          if(holder&&holder.activeSelf){
             if(smoke)smoke.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
             holder.SetActive(false);
          }
          return;
       }
       if(!right)return;
       if(!holder)CreateProp();
       if(!holder.activeSelf){
          holder.SetActive(true);
          smoke.Play(true);
       }
    }catch(Exception ex){
       ReleaseProp();propError=true;
       entry.Logger.Error("Mouthpiece unavailable: "+ex.Message);
       entry.Logger.Error(ex.ToString());
    }
 }
 bool Tick(float dt){
    RestoreHip();
    var player=Game.HasInstance?Game.Instance.Player:null;
    if(player==null||!SupportsMode(Game.Instance.CurrentMode)){EndMotion();return false;}

    var view=unit?.View;
    var manager=view?view.AnimationManager:null;
    var handle=manager?manager.LocoMotionHandle:null;
    if(root&&(!manager||!manager.Animator||manager.Animator.transform!=root)){ReleaseProp();root=null;}
    var action=handle?.Action as WarhammerUnitAnimationActionLocoMotionHuman;
    var active=handle?.ActiveAnimation;
    if(!manager||!manager.Animator||manager.IsInDollRoom||manager.IsInCombat||
       manager.IsInExclusiveState||manager.IsDead||manager.IsProne||manager.IsSleeping||manager.IsUnconscious||
       manager!=owner){EndMotion();return false;}
    if((handle!=null&&!action)||YieldToGame(manager,Game.Instance.CurrentMode)){EndMotion();return false;}
    var clip=active==null?null:active.GetActiveClip();
    if(clip&&checkedClip!=clip){
       checkedClip=clip;
       var name=clip.name;
       runClip=CassiaRun(name);idleClip=name=="Cassia_Freehands_MHA_LoMo_Idle_NonCombat";
       walkClip=name.IndexOf("_Walk_Noncombat",StringComparison.OrdinalIgnoreCase)>=0;
    }
    bool idle=clip&&(clip==standing||idleClip||(action&&action.NonCombatIdle&&action.NonCombatIdle.AnimationClip==clip));
    bool moving=view.MovementAgent!=null&&view.MovementAgent.IsReallyMoving;
    bool gait=manager.WalkSpeedType==Code.Visual.Animation.WalkSpeedType.Walk;
    bool cassia=(mask&2)!=0&&clip&&runClip;
    float weight=clip?active.GetWeight():0f;
    stopWindow=cassia?1f:Mathf.Max(0,stopWindow-Mathf.Max(0,dt));
    bool walkingClip=clip&&walkClip;
    bool running=cassia||HoldStop(stopWindow,manager.IsStopping,moving,idle,walkingClip,weight);
    bool walking=!running&&clip&&!runClip&&(walkingClip||(gait&&(moving||manager.IsStopping)));
    if(walking)stopWindow=0;
    if(!running&&runClip&&clip){EndMotion();return false;}
    if(walking&&(mask&1)==0){EndMotion();return false;}
    if(!running&&!walking&&(!idle||moving)){EndMotion();return false;}
    if(!running&&stopWindow>0)weight=1;
        // The game crossfades its underlying start, loop and stop clips separately.
    // The local pose spans all three, so keep its weight through those changes.
    if(running||runMix>0||walking||walkMix>0||tracking)weight=1;
    if(weight<=0.01f){EndMotion();return false;}
    var animator=manager.Animator.transform;
    if(root!=animator||joints.Count==0||!joints[0].bone){
       ReleaseProp();skirt.Clear();joints.Clear();root=animator;
       var position=root.Find("UMA_Male_Rig/Global/Position");
       if(!position)throw new InvalidOperationException("Expected human skeleton under "+root.name);
       Bind(position,"Position");
       hips=position.Find("Pelvis");
       leftFoot=position.Find("Pelvis/L_Pre_Up_Leg/L_Up_leg/L_leg/L_foot");
       rightFoot=position.Find("Pelvis/R_Pre_Up_Leg/R_Up_leg/R_leg/R_foot");
       leftToe=leftFoot?leftFoot.Find("L_toe"):null;
       rightToe=rightFoot?rightFoot.Find("R_toe"):null;
       idleLeftToe=ToeIndex(pose,"L");idleRightToe=ToeIndex(pose,"R");
       leftToeIndex=ToeIndex(poses[4],"L");rightToeIndex=ToeIndex(poses[4],"R");
       entry.Logger.Log("Walk pelvis sway and toe tracks. Left "+(leftToe&&leftToeIndex>=0)+", right "+(rightToe&&rightToeIndex>=0));
       if(!hips||!leftFoot||!rightFoot)entry.Logger.Log("Foot placement unavailable on this rig.");
       int positions=0;
       foreach(var item in skirt)if(item.translation>=0)positions++;
       entry.Logger.Log("Walk skirt matched "+skirt.Count+"/8 rotations and "+positions+"/3 positions.");
       if(joints.Count!=34)throw new InvalidOperationException("Matched "+joints.Count+" of 34 expected joints.");
       blend=0;logged=false;
    }
    if(!logged){entry.Logger.Log("Chorda bound to "+unit.CharacterName);logged=true;}
    if(!running&&!walking&&idle&&!moving&&playing==0&&(mask&4)==0){
       EndMotion();
       if((mask&8)!=0)ready=manager;
       return false;
    }
    dt=Mathf.Max(0,dt);
    var walk=poses[4];
    var positionNow=view.transform.position;
    if(running){
       StopTimed();
       if(!runLogged&&cassia){entry.Logger.Log("Right arm and holder active over "+clip.name);runLogged=true;}
       // Keep gentle arm movement at the authored tempo, independent of run speed.
       walkTime=(walkTime+dt)%walk.duration;
    }else if(walking){
       if(!walkLogged){entry.Logger.Log("Local walk active over "+clip.name);walkLogged=true;}
       ready=null;
       if(tracking){
          var diff=positionNow-lastPosition;
          walkTime=StepTime(walkTime,Mathf.Sqrt(diff.x*diff.x+diff.z*diff.z),walk.duration);
       }
       if(walkMix>=1f)StopTimed();
    }
    tracking=walking;
    lastPosition=positionNow;
    walkMix=Mathf.MoveTowards(walkMix,walking?1f:0f,dt*6f);
    // A standalone run never borrows the Chorda standing pose on entry.
    if(running&&(mask&4)==0&&walkMix==0)runMix=1;
    else runMix=Mathf.MoveTowards(runMix,running?1f:0f,dt*6f);
    float armMix=Mathf.Clamp01(walkMix+runMix);
    if(armMix>0)walk.Sample(walkTime);
    else walkTime=0;
    time=(time+dt)%pose.duration;
    pose.Sample(time);
    blend=Mathf.MoveTowards(blend,1,dt*5);
    float amount=blend*Mathf.Clamp01(weight);
    var variant=poses[playing];
    float mix=0;
    if(playing!=0){
       elapsed+=dt;
       if(elapsed>=variant.duration){
          StopTimed();
          if((mask&4)==0&&!walking&&!running){EndMotion();ready=manager;return false;}
       }
       else{
          variant.Sample(elapsed);
          mix=Mathf.SmoothStep(0f,1f,Mathf.Min(elapsed,variant.duration-elapsed)/0.2f);
       }
    }
    if((mask&4)==0&&playing!=0&&!walking&&!running)amount=mix*Mathf.Clamp01(weight);
    foreach(var joint in joints){
       if(!joint.bone){ReleaseProp();root=null;return false;}
       float jointWeight=joint.holdingArm?amount:amount*(1-runMix);
       if(jointWeight<=0)continue;
       float gaitMix=joint.holdingArm?armMix:Mathf.Clamp01(walkMix/(1-runMix));
       var q=pose.Rotation(joint.slots[0]);
       if(playing!=0)q=Quaternion.Slerp(q,variant.Rotation(joint.slots[playing]),joint.gripFinger?mix*(1-walkMix):mix);
       // Keep the calibrated fingers curled around the same prop as the wrist swings.
       if(gaitMix>0&&!joint.gripFinger)q=Quaternion.Slerp(q,walk.Rotation(joint.slots[4]),gaitMix);
       joint.bone.localRotation=Quaternion.Slerp(joint.bone.localRotation,joint.before*q*joint.after,jointWeight);
    }
    float bodyAmount=amount*(1-runMix);
    if(hips)originalHip=hips.localPosition;
    if(bodyAmount>0&&walkMix<1)GroundIdle(positionNow.y,amount*Mathf.Max(0,1-armMix),variant,mix);
    if(walkMix>0&&bodyAmount>0){
       GroundWalk(positionNow.y,Mathf.Min(walkMix*amount,bodyAmount),walkTime/walk.duration);
       skirtActive=true;
       foreach(var item in skirt)item.Apply(walk,Mathf.Min(walkMix*amount,bodyAmount));
    }else RestoreSkirt();
    if(holder){
       var baseRot=pose.Rotation(pose.socketRotation);
       holder.transform.localRotation=playing==0?baseRot:Quaternion.Slerp(baseRot,variant.Rotation(variant.socketRotation),mix*(1-walkMix));
    }
    bool visible=amount>=(holder&&holder.activeSelf?0.65f:0.97f);
    if((mask&8)!=0&&!walking&&!running&&armMix==0)ready=manager;else ready=null;
    return visible;
 }
}}
