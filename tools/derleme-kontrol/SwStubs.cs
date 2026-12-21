// Derleme kontrolü için SolidWorks API taslağı (yalnızca imzalar).
using System;
namespace SolidWorks.Interop.swpublished { public interface ISwAddin { bool ConnectToSW(object ThisSW, int Cookie); bool DisconnectFromSW(); } }
namespace SolidWorks.Interop.swconst {
 public enum swDocumentTypes_e { swDocNONE=0, swDocPART=1, swDocASSEMBLY=2, swDocDRAWING=3 }
 public enum swOpenDocOptions_e { swOpenDocOptions_Silent=1, swOpenDocOptions_ReadOnly=2 }
 public enum swSaveAsVersion_e { swSaveAsCurrentVersion=0 }
 public enum swSaveAsOptions_e { swSaveAsOptions_Silent=1 }
 public enum swExportToDWG_e { swExportToDWG_ExportSheetMetal=1 }
 public enum swRebuildOnActivation_e { swUserDecision=0, swDontRebuildActiveDoc=1, swRebuildActiveDoc=2 }
 public enum swExportDataFileType_e { swExportPdfData=1 }
 public enum swExportDataSheetsToExport_e { swExportData_ExportCurrentSheet=1, swExportData_ExportAllSheets=2, swExportData_ExportSpecifiedSheets=3 }
 public enum swUserPreferenceIntegerValue_e { swStepAP, swDxfMultiSheetOption, swUnitsLinear }
 public enum swUserPreferenceOption_e { swDetailingNoOptionSpecified=0 }
 public enum swLengthUnit_e { swMM=0, swCM=1, swMETER=2, swINCHES=3, swFEET=4, swFEETINCHES=5 }
 public enum swDxfMultisheet_e { swDxfActiveSheetOnly=0, swDxfSeparateSheets=1, swDxfMultiSheet=2 }
 public enum swCustomInfoType_e { swCustomInfoText=30 }
 public enum swCustomPropertyAddOption_e { swCustomPropertyReplaceValue=2 }
 public enum swFeatureSuppressionAction_e { swSuppressFeature=0, swUnSuppressFeature=1 }
 public enum swInConfigurationOpts_e { swThisConfiguration=1 }
 public enum swBodyType_e { swSolidBody=0 }
 public enum swCutListType_e { swSolidBodyCutList=1, swSheetmetalCutlist=2, swWeldmentCutlist=3 }
 public enum swComponentVisibilityState_e { swComponentHidden=0, swComponentVisible=1 }
 public enum swComponentSuppressionState_e { swComponentFullyResolved=2 }
 public enum swCommandItemType_e { swMenuItem=1, swToolbarItem=2 }
 public enum swCommandTabButtonTextDisplay_e { swCommandTabButton_NoText=0, swCommandTabButton_TextBelow=2, swCommandTabButton_TextHorizontal=4 }
}
namespace SolidWorks.Interop.sldworks {
 public interface SldWorks { object ActiveDoc {get;} ModelDoc2 OpenDoc6(string a,int b,int c,string d,ref int e,ref int f); void CloseDoc(string n);
   object ActivateDoc3(string n,bool b,int o,ref int e); object GetOpenDocumentByName(string n); object GetExportFileData(int t);
   bool SetUserPreferenceIntegerValue(int p,int v); int GetUserPreferenceIntegerValue(int p); void DocumentVisible(bool v,int t);
   bool SetAddinCallbackInfo2(int i,object o,int c); CommandManager GetCommandManager(int c); string RevisionNumber(); string GetUserPreferenceStringValue(int p); object NewDocument(string t,int ps,double w,double h); bool GetUserPreferenceToggle(int p); void SetUserPreferenceToggle(int p,bool v); bool GetPreviewBitmapFile(string d,string c,string b); object GetDocumentDependencies2(string Document,bool Traverseflag,bool Searchflag,bool AddReadOnlyInfo); }
 public interface ICommandManager { CommandGroup CreateCommandGroup2(int id,string t,string tt,string h,int p,bool ig,ref int e); bool RemoveCommandGroup2(int id,bool r);
   CommandTab GetCommandTab(int dt,string n); CommandTab AddCommandTab(int dt,string n); bool RemoveCommandTab(CommandTab t); }
 public interface CommandManager : ICommandManager {}
 public interface ICommandGroup { int AddCommandItem2(string n,int p,string h,string t,int i,string cb,string en,int uid,int opt); bool HasToolbar{get;set;} bool HasMenu{get;set;}
   bool Activate(); object IconList{get;set;} object MainIconList{get;set;} int get_CommandID(int i); }
 public interface CommandGroup : ICommandGroup {}
 public interface CommandTab { CommandTabBox AddCommandTabBox(); }
 public interface CommandTabBox { bool AddCommands(object ids,object tt); }
 public interface ModelDoc2 { new int GetType(); string GetPathName(); string GetTitle(); ModelDocExtension Extension{get;} ConfigurationManager ConfigurationManager{get;}
   bool ShowConfiguration2(string n); bool EditRebuild3(); object SelectionManager{get;} void GraphicsRedraw2(); bool Save3(int o,ref int e,ref int w);
   object FirstFeature(); object GetActiveConfiguration(); object GetConfigurationNames(); void SetSaveFlag(); bool GetSaveFlag(); bool Visible{get;set;} void ClearSelection2(bool a); void UnblankSketch(); void BlankSketch(); object GetModelViewNames(); bool ForceRebuild3(bool t); SketchManager SketchManager{get;} int GetConfigurationCount(); }
 public interface SketchManager { SketchPicture InsertSketchPicture(string f); }
 public interface SketchPicture { bool SetOrigin(double x,double y); bool SetSize(double w,double h,bool k); }
 public interface Face2 { object MaterialPropertyValues{get;set;} double GetArea(); object GetSurface(); bool FaceInSurfaceSense(); object GetTessTriangles(bool NoConversion); object GetEdges(); }
 public interface Surface { bool IsCylinder(); bool IsCone(); bool IsTorus(); bool IsPlane(); object CylinderParams{get;} object ConeParams{get;} object TorusParams{get;} object PlaneParams{get;} }
 public interface Edge { object GetCurve(); object GetCurveParams2(); }
 public interface Curve { object Evaluate2(double Parameter,int NumDerivs); }
 public interface PartDoc { bool ExportToDWG2(string f,string m,int a,bool s,object al,bool x,bool y,int o,object v); object GetBodies2(int t,bool v); string GetMaterialPropertyName2(string c,out string db); object GetPartBox(bool r); object MaterialPropertyValues{get;set;} }
 public interface AssemblyDoc { object GetComponents(bool t); int ResolveAllLightWeightComponents(bool w); }
 public interface DrawingDoc { object GetSheetNames(); object GetCurrentSheet(); bool SetupSheet5(string n,int ps,int t,double s1,double s2,bool fa,string tn,double w,double h,string pv,bool r);
   View CreateFlatPatternViewFromModelView3(string m,string c,double x,double y,double z,bool hb,bool f); View CreateDrawViewFromModelView3(string m,string v,double x,double y,double z); object GetFirstView(); bool ActivateSheet(string n); void EditSheet(); }
 public interface Sheet { string GetName(); object GetProperties2(); }
 public interface View { object GetOutline(); object Position{get;set;} string ReferencedConfiguration{get;set;} bool ShowSheetMetalBendNotes{get;set;} int GetBendLineCount(); object GetNextView(); ModelDoc2 ReferencedDocument{get;} int UseSheetScale{get;set;} object ScaleRatio{get;set;} double ScaleDecimal{get;set;} }
 public interface ModelDocExtension { bool SaveAs(string n,int v,int o,object d,ref int e,ref int w); object CreateMassProperty(); object GetPackAndGo(); object SavePackAndGo(PackAndGo p);
   CustomPropertyManager get_CustomPropertyManager(string c); int GetUserPreferenceInteger(int p,int o); bool SetUserPreferenceToggle(int p,int o,bool v); int ToolboxPartType{get;set;} }
 public interface CustomPropertyManager { object GetNames(); int Get5(string n,bool c,out string v,out string r,out bool w); bool Get4(string n,bool c,out string v,out string r); int Add3(string n,int t,string v,int o); int Delete2(string n); }
 public interface MassProperty { double Mass{get;} double Volume{get;} double SurfaceArea{get;} object CenterOfMass{get;} }
 public interface Configuration { string Name{get;} }
 public interface ConfigurationManager { Configuration ActiveConfiguration{get;} }
 public interface Feature { string GetTypeName2(); object GetNextFeature(); object GetFirstSubFeature(); object GetNextSubFeature(); object GetDefinition(); object GetSpecificFeature2();
   bool IsSuppressed(); bool SetSuppression2(int a,int o,object c); CustomPropertyManager CustomPropertyManager{get;} string Name{get;set;} int Visible{get;} bool Select2(bool a,int m); }
 public interface SheetMetalFeatureData { double Thickness{get;set;} }
 public interface BodyFolder { bool UpdateCutList(); object GetBodies(); int GetCutListType(); int GetBodyCount(); }
 public interface Body2 { object GetBodyBox(); object GetFaces(); object GetMassProperties(double Density); }
 public interface SelectionMgr { object GetSelectedObjectsComponent4(int i,int m); int GetSelectedObjectCount2(int m); int GetSelectedObjectType3(int i,int m); object GetSelectedObject6(int i,int m); }
 public interface Component2 { bool IsSuppressed(); bool IsEnvelope(); bool ExcludeFromBOM{get;set;} int Visible{get;set;} int SetSuppression2(int s);
   void SetMaterialPropertyValues2(object v,int o,object c); bool RemoveMaterialProperty2(int o,object c); object GetModelDoc2(); string GetPathName();
   string ReferencedConfiguration{get;set;} object GetParent(); string Name2{get;set;} object GetBodies3(int BodyType,out object BodiesInfo); }
 public interface ExportPdfData { bool SetSheets(int w,object s); bool ViewPdfAfterSaving{get;set;} }
 public interface PackAndGo { bool IncludeDrawings{get;set;} bool IncludeSimulationResults{get;set;} bool IncludeToolboxComponents{get;set;} bool FlattenToSingleFolder{get;set;} bool SetSaveToName(bool b,string f); }
}
namespace SolidWorks.Interop.swconst { public enum swVisibilityState_e { swVisibilityStateHide=1, swVisibilityStateShown=2 } }
namespace SolidWorks.Interop.swconst { public enum swUserPreferenceStringValue_e { swDefaultTemplateDrawing } public enum swDwgPaperSizes_e { swDwgPapersUserDefined=12 }
 public enum swDwgTemplates_e { swDwgTemplateNone=12 } public enum swUserPreferenceToggle_e { swDXFDontShowMap, swDetailingAutoInsertCenterMarksForHoles } }
namespace SolidWorks.Interop.swconst { public enum swSelectType_e { swSelFACES=2 } }
