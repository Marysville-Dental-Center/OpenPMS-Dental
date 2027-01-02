// READS-S3 (docs/specs/api-reads.md, section 15; docs/port-notes/READS-S3.md): the Family module itself, with a scratch database and the stand-in of the API: a patient looks the same, cell by cell, read from
// either; no question goes to the database; while a patient is on the way nothing can be done with the one before; what follows a choice comes after the drawing. And the module's own faults (part D), on
// both ways. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using DiscountPlan=OpenPmsDentalBusiness.DiscountPlan;
using DiscountPlanSub=OpenPmsDentalBusiness.DiscountPlanSub;
using Interval=OpenPmsDentalBusiness.Interval;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class FamilyModuleTests {
		private static readonly string[] _arrayGrids=new[] { "gridPat","gridFamily","gridRecall","gridIns","gridSuperFam","gridPatientClones" };
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static FamilyDb _familyDb=null!;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsFamily").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_familyDb=FamilyDb.Fill();
			AddPicture();
		}

		///<summary>In an image folder of the test's own.</summary>
		private static void AddPicture() {
			string folder=Path.Combine(_folderTemp,"Images");
			foreach(char letter in "ABCDEFGHIJKLMNOPQRSTUVWXYZ") {
				Directory.CreateDirectory(Path.Combine(folder,letter.ToString()));
			}
			string folderPatient=Path.Combine(folder,"S",_familyDb.Anna.ImageFolder);
			Directory.CreateDirectory(folderPatient);
			Prefs.UpdateString(PrefName.DocPath,folder);
			using(Bitmap bitmap=new Bitmap(60,40)) {
				using Graphics g=Graphics.FromImage(bitmap);
				g.Clear(Color.SeaGreen);
				bitmap.Save(Path.Combine(folderPatient,"picture.png"));
			}
			Def def=Defs.GetDefsForCategory(DefCat.ImageCats,true).FirstOrDefault(x => x.ItemValue.Contains("P"))!;
			OpenPmsDentalBusiness.Crud.DocumentCrud.Insert(new Document { PatNum=_familyDb.Anna.PatNum,DocCategory=def.DefNum,FileName="picture.png",Description="Sample",DateCreated=new DateTime(2026,1,2),
				ImgType=ImageType.Photo });
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}
		#endregion The practice

		#region The rig
		///<summary>The module in a window far off the screen, with both ways to read.</summary>
		private sealed class ModuleRig:IDisposable {
			private readonly Form _form;
			private readonly bool _isApi;
			private readonly Dictionary<long,FamilyFacts> _dictFacts=new Dictionary<long,FamilyFacts>();
			public readonly ControlFamily Module=new ControlFamily { Dock=DockStyle.Fill };
			public readonly PatientsKit? Kit;
			public readonly FamilyPractice? Practice;
			///<summary>What the module told the main window, in order.</summary>
			public readonly List<string> ListTold=new List<string>();

			///<summary>isHosted: in a window of the program, as in the main window.</summary>
			public ModuleRig(bool isApi,bool isHosted=false) {
				_isApi=isApi;
				ScratchDb.Connect(_dbName);
				if(isApi) {
					foreach(Patient patient in new[] { _familyDb.Anna,_familyDb.Ben,_familyDb.Dora,_familyDb.Clone,_familyDb.Olga }) {
						_dictFacts[patient.PatNum]=_familyDb.GetFacts(patient.PatNum);//while the program still reads the database
					}
					Document document=Documents.GetPatPictFromDb(_familyDb.Anna.PatNum);
					_dictFacts[_familyDb.Anna.PatNum].Picture=new ApiDocument { DocNum=document.DocNum,PatNum=document.PatNum,DocCategory=document.DocCategory,FileName=document.FileName,ImgType=document.ImgType.ToString() };
					Kit=new PatientsKit();
					ApiRouting.FuncIsRoutedOverride=x => false;
					Practice=new FamilyPractice(Kit.Server) { FuncGetFacts=x => _dictFacts.GetValueOrDefault(x) };
					ApiEventStream apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
					apiEventStream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.Now),out _);
					ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(apiEventStream);
					PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
				}
				Security.CurUser=null;//the kit's is not in the database
				Cache.Refresh(InvalidType.Security);
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
				GlobalFormOpenDental.EventPatientSelected+=PatientSelected;
				Module.ModuleRefreshed+=(sender,patNum) => ListTold.Add("refreshed "+GetName(patNum));
				_form=isHosted ? new ModuleHost(Module) : new Form { ClientSize=new Size(1500,900) };
				_form.StartPosition=FormStartPosition.Manual;
				_form.Location=new Point(-6000,0);
				_form.ShowInTaskbar=false;
				if(!isHosted) {
					_form.Controls.Add(Module);
				}
				_form.Show();
				Module.InitializeOnStartup();
			}

			private static string GetName(long patNum) {
				return patNum==0 ? "nobody" : new[] { _familyDb.Anna,_familyDb.Ben,_familyDb.Dora,_familyDb.Clone,_familyDb.Olga,_familyDb.Merged }.First(x => x.PatNum==patNum).FName;
			}

			private void PatientSelected(object? sender,PatientSelectedEventArgs e) {
				ListTold.Add("selected "+GetName(e.Patient_.PatNum));
			}

			public FamilyFacts FactsOf(Patient patient) => _dictFacts[patient.PatNum];

			private object? GetField(string field) => typeof(ControlFamily).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(Module);

			public Patient? Shown => (Patient?)GetField("_patient");
			public ScreenNoticePanel? Notice => (ScreenNoticePanel?)GetField("_screenNoticePanel");
			public GridOD Grid(string name) => (GridOD)GetField(name)!;

			public void WaitUntil(Func<bool> func,string what) {
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
				while(!func()) {
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what);
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			public void Pump(int ms) {
				DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
				while(DateTime.Now<dateTimeEnd) {
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			public void WaitShown() {
				if(_isApi) {
					WaitUntil(() => (((ApiScreen<FamilyModuleQuestion,FamilyModuleData>?)GetField("_apiScreenFamily"))?.State??ScreenLoadState.Loading)==ScreenLoadState.Shown && !(bool)GetField("_isAfterAsked")!,"the patient");
				}
				Pump(150);//the picture comes in the background
			}

			public void Show(Patient patient) {
				Module.ModuleSelected(patient.PatNum);
				WaitShown();
			}

			///<summary>Everything the module shows, line by line.</summary>
			public string GetText() {
				List<string> listLines=new List<string>();
				foreach(string grid in _arrayGrids) {
					GridOD gridOD=Grid(grid);
					listLines.Add("== "+grid+": "+string.Join(" | ",gridOD.Columns.Select(x => x.Heading)));
					listLines.AddRange(gridOD.ListGridRows.Select(x => string.Join(" | ",x.Cells.Select(y => y.Text+(y.Bold==YN.Yes ? " (bold)" : "")+(y.ColorText.IsEmpty ? "" : " ("+y.ColorText.Name+")")))));
					listLines.Add("selected: "+string.Join(",",gridOD.SelectedIndices));
				}
				listLines.Add("== toolbar: "+string.Join(" | ",((ToolBarOD)GetField("toolBarMain")!).Buttons.Cast<ODToolBarButton>().Select(x => x.Text+(x.Enabled ? "" : " (off)"))));
				return string.Join("\n",listLines);
			}

			public string RowOf(string label) {
				return Grid("gridPat").ListGridRows.Single(x => x.Cells[0].Text==label).Cells[1].Text;
			}

			public Bitmap Draw() {
				Bitmap bitmap=new Bitmap(Module.Width,Module.Height);
				Module.DrawToBitmap(bitmap,new Rectangle(Point.Empty,Module.Size));
				return bitmap;
			}

			public List<string> TakeCalls() {
				List<string> listCalls=Kit!.Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Split('?')[0].Substring("/api/v1".Length)).ToList();
				Kit.Server.ClearRequests();
				return listCalls;
			}

			public void Click(string grid,int row) {
				typeof(ControlFamily).GetMethod(grid+"_CellClick",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(Module,new object[] { Module,new ODGridClickEventArgs(0,row,MouseButtons.Left) });
			}

			public void Dispose() {
				GlobalFormOpenDental.EventPatientSelected-=PatientSelected;
				_form.Dispose();
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				Kit?.Dispose();
			}
		}
		#endregion The rig

		#region Both ways
		///<summary>The toolbar is made at the start, before anybody is chosen: Communication was grey then, and stayed so with a patient on the screen.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void Communication_CanBePressed_OnceAPatientIsShown() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Module.CrmCommunicationAvailable=true;
				moduleRig.Module.LayoutToolBar();//as the main window does at the start
				bool IsOn() => WindowRig.Get<ToolBarOD>(moduleRig.Module,"toolBarMain").Buttons.Cast<ODToolBarButton>().Single(x => x.Tag?.ToString()=="CrmCommunication").Enabled;
				Assert.IsFalse(IsOn(),"Nobody is chosen.");
				moduleRig.Show(_familyDb.Anna);
				Assert.IsTrue(IsOn());
				moduleRig.Module.ModuleSelected(0);
				moduleRig.Pump(150);
				Assert.IsFalse(IsOn(),"Nobody again.");
			});
		}

		///<summary>All six lists with their colors, the toolbar and the picture: a patient with everything, a child, the head of another family, a clone.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void APatient_LooksTheSame_FromTheDatabase_AndFromTheApi() {
			WindowRig.Run(() => {
				Patient[] arrayPatients=new[] { _familyDb.Anna,_familyDb.Ben,_familyDb.Dora,_familyDb.Clone };
				List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
				List<Bitmap>[] arrayBitmaps=new[] { new List<Bitmap>(),new List<Bitmap>() };
				foreach(bool isApi in new[] { false,true }) {
					using ModuleRig moduleRig=new ModuleRig(isApi);
					moduleRig.Show(_familyDb.Olga);
					moduleRig.Draw().Dispose();//the first picture of a process can differ from its own second one
					moduleRig.Show(arrayPatients[0]);
					if(isApi) {
						ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients || x==ApiArea.InsuranceSetup;//as when it is switched on: what is saved is told by the API
						moduleRig.TakeCalls();
					}
					foreach(Patient patient in arrayPatients) {
						moduleRig.Show(patient);
						arrayTexts[isApi ? 1 : 0].Add(moduleRig.GetText());
						arrayBitmaps[isApi ? 1 : 0].Add(moduleRig.Draw());
					}
					if(isApi) {
						CollectionAssert.AreEqual(arrayPatients.Skip(1).Select(x => "GET /familymodules/"+x.PatNum).ToList(),moduleRig.TakeCalls(),"The first is shown already.");
					}
				}
				for(int i=0;i<arrayPatients.Length;i++) {
					Assert.AreEqual(arrayTexts[0][i],arrayTexts[1][i],arrayPatients[i].FName);
					Assert.AreEqual("",Compare(arrayBitmaps[0][i],arrayBitmaps[1][i]),arrayPatients[i].FName);
				}
				//That it is no comparison of nothing
				foreach(string text in new[] { "Fictional Dental","Example Works","Sample Mutual","Pending Dental","Ollie","3/14/2025","Sample recall note","Sample school","Referrer","4/5/2026","Sample old value","Ortho" }) {
					StringAssert.Contains(arrayTexts[1][0],text);
				}
				arrayBitmaps.SelectMany(x => x).ToList().ForEach(x => x.Dispose());
			});
		}

		private static string Compare(Bitmap bitmapA,Bitmap bitmapB) {
			int count=0;
			Rectangle rectangle=Rectangle.Empty;
			for(int y=0;y<bitmapA.Height;y++) {
				for(int x=0;x<bitmapA.Width;x++) {
					if(bitmapA.GetPixel(x,y)!=bitmapB.GetPixel(x,y)) {
						count++;
						rectangle=count==1 ? new Rectangle(x,y,1,1) : Rectangle.Union(rectangle,new Rectangle(x,y,1,1));
					}
				}
			}
			return count==0 ? "" : count+" pixels differ, within "+rectangle;
		}

		///<summary>Also the columns that the module itself does not show: the windows it opens and the dashboard get these rows. By every public field of the program's row, but those that the API has no
		///column for.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void EveryRow_IsTheSame_ColumnByColumn() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				List<FamilyModules.LoadData> listLoadDatas=new List<FamilyModules.LoadData>();
				Patient[] arrayPatients=new[] { _familyDb.Anna,_familyDb.Ben,_familyDb.Dora };
				foreach(Patient patient in arrayPatients) {
					FamilyModules.GetLoadData(patient.PatNum,doCreateSecLog:false);//A patient's first reading makes the row of notes, and gives it as made, not as read
				}
				listLoadDatas.AddRange(arrayPatients.Select(x => FamilyModules.GetLoadData(x.PatNum,doCreateSecLog:false)));
				int count=0;
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				for(int i=0;i<arrayPatients.Length;i++) {
					FamilyModules.LoadData loadData=listLoadDatas[i];
					FamilyModules.LoadData loadDataApi=FamilyModules.GetLoadData(arrayPatients[i].PatNum,doCreateSecLog:true);
					void Check<T>(IEnumerable<T> rows,IEnumerable<T> rowsApi,params string[] arrayFields) where T:TableBase {
						T[] array=rows.Where(x => x!=null).ToArray();
						T[] arrayApi=rowsApi.Where(x => x!=null).ToArray();
						Assert.AreEqual(array.Length,arrayApi.Length,typeof(T).Name);
						FieldInfo[] arrayInfos=typeof(T).GetFields(BindingFlags.Instance|BindingFlags.Public).Where(x => arrayFields.Length==0 ? !OpenPmsDentalBusiness.Api.Rows.ApiRowTables.Get<T>().NotServed.ContainsKey(x.Name)
							: arrayFields.Contains(x.Name)).ToArray();
						for(int j=0;j<array.Length;j++) {
							foreach(FieldInfo fieldInfo in arrayInfos) {
								object? value=fieldInfo.GetValue(array[j]);
								object? valueApi=fieldInfo.GetValue(arrayApi[j]);
								Assert.AreEqual(value is Interval interval ? interval.ToString() : value,valueApi is Interval intervalApi ? intervalApi.ToString() : valueApi,arrayPatients[i].FName+", "+typeof(T).Name+"."+fieldInfo.Name);
								count++;
							}
						}
					}
					Check(loadData.Fam.ListPats,loadDataApi.Fam.ListPats);
					Check(new[] { loadData.Pat },new[] { loadDataApi.Pat });
					Check(new[] { loadData.PatNote },new[] { loadDataApi.PatNote });
					Check(loadData.ListPatPlans,loadDataApi.ListPatPlans);
					//Of the patient's own coverage; the database's reading has the whole family's
					Check(loadData.ListPatPlans.Select(x => loadData.ListInsSubs.Find(y => y.InsSubNum==x.InsSubNum)!),loadDataApi.ListInsSubs);
					Check(loadDataApi.ListInsPlans.Select(x => loadData.ListInsPlans.Find(y => y.PlanNum==x.PlanNum)!),loadDataApi.ListInsPlans);
					Check(loadData.ListBenefits,loadDataApi.ListBenefits);
					Check(loadData.ListRecalls,loadDataApi.ListRecalls,typeof(OpenPmsDentalBusiness.Recall).GetFields().Select(x => x.Name).ToArray());
					Check(loadData.ArrPatFields,loadDataApi.ArrPatFields);
					Check(loadData.ListRefAttaches,loadDataApi.ListRefAttaches);
					Check(loadData.ListGuardians,loadDataApi.ListGuardians);
					Check(loadData.ListPatRestricts,loadDataApi.ListPatRestricts);
					Check(loadData.SuperFamilyMembers,loadDataApi.SuperFamilyMembers,"PatNum","Guarantor","SuperFamily","LName","FName","MiddleI","Preferred","PatStatus","HasSuperBilling");
					Check(loadData.SuperFamilyGuarantors,loadDataApi.SuperFamilyGuarantors,"PatNum","Guarantor");
					Check(loadData.ListPatientsClones,loadDataApi.ListPatientsClones,"PatNum","LName","FName","MiddleI","Preferred","PatStatus","ClinicNum");
					Check(loadData.ListDefLinksSpecialty,loadDataApi.ListDefLinksSpecialty,"FKey","DefNum","LinkType");
					Assert.AreEqual(loadData.PayorTypeDesc,loadDataApi.PayorTypeDesc);
					Assert.AreEqual(loadData.HasPatPict,loadDataApi.HasPatPict);
					Assert.AreEqual(loadData.ResponsibleParty?.PatNum??0,loadDataApi.ResponsibleParty?.PatNum??0);
					foreach(Patient patient in loadData.Fam.ListPats) {
						Assert.AreEqual(PatientLinks.WasPatientMerged(patient.PatNum,loadData.ListMergeLinks),PatientLinks.WasPatientMerged(patient.PatNum,loadDataApi.ListMergeLinks));
					}
				}
				Console.WriteLine("Values compared: "+count);
				Assert.IsTrue(count>800,"Values compared: "+count);
			});
		}

		///<summary>The point of the whole piece: one call, and the window asks the database nothing.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ThroughTheApi_ThePatientCostsNoQuestionToTheDatabase() {
			WindowRig.Run(() => {
				Assert.IsTrue(GetCommands(isApi:false).Count>20,"The monitor sees today's questions.");
				List<string> listCommands=GetCommands(isApi:true);
				Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
			});
		}

		///<summary>What the window's thread asks the database for one patient.</summary>
		private static List<string> GetCommands(bool isApi) {
			using ModuleRig moduleRig=new ModuleRig(isApi);
			moduleRig.Show(_familyDb.Ben);//what is read once per start is read
			moduleRig.Show(_familyDb.Dora);
			List<string> listCommands=new List<string>();
			QueryMonitor queryMonitor=new QueryMonitor { IsMonitoring=true };
			queryMonitor.Fired+=e => {
				if(e.Tag is DbQueryObj dbQueryObj) {
					lock(listCommands) {
						listCommands.Add(dbQueryObj.Command);
					}
				}
			};
			QueryMonitor.Monitor=queryMonitor;
			try {
				moduleRig.Show(_familyDb.Anna);
			}
			finally {
				QueryMonitor.Monitor=null;//this thread's own
			}
			return listCommands;
		}
		#endregion Both ways

		#region Its commands
		private static Action<Form> Press(string text) {
			return form => {
				Control? control=form.Controls.OfType<IButtonControl>().Cast<Control>().FirstOrDefault(x => x.Text.Replace("&","")==text);
				control?.BeginInvoke(new Action(() => ((IButtonControl)control).PerformClick()));
			};
		}

		///<summary>Which of the clones is the original comes with the module, and the question before Break says it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void BreakClone_KnowsWhoIsTheOriginal_BothWays() {
			foreach(bool isApi in new[] { false,true }) {
				List<string> listMessages=WindowRig.Run(() => {
					using ModuleRig moduleRig=new ModuleRig(isApi);
					foreach(Patient patient in new[] { _familyDb.Clone,_familyDb.Anna }) {
						moduleRig.Show(patient);
						WindowRig.Call(moduleRig.Module,"ToolButBreakClone_Click");
					}
				},form => {
					Press("No")(form);
					return true;
				});
				Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
				StringAssert.Contains(listMessages[0],"Break the currently selected clone");
				StringAssert.Contains(listMessages[1],"The original patient clone is currently selected");
			}
		}

		///<summary>With a collection agency: the API's refusal brings the question, and Yes the same move again.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AMove_AsksWhenTheApiSaysThatTheFamilyIsWithACollectionAgency() {
			foreach(string answer in new[] { "OK","Cancel" }) {
				List<bool> listMoves=new List<bool>();
				List<string> listMessages=WindowRig.Run(() => {
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					moduleRig.Show(_familyDb.Ben);
					WindowRig.CallThis(moduleRig.Module,"TryMove",new Action<bool>(x => {
						listMoves.Add(x);
						if(!x) {
							throw new ApiException("movePatient",409,"sent_to_collections","","The family is with a collection agency.");
						}
					}));
				},form => {
					Press(answer)(form);
					return true;
				});
				StringAssert.Contains(listMessages.Single(),"has been sent to TSI");
				CollectionAssert.AreEqual(answer=="OK" ? new[] { false,true } : new[] { false },listMoves);
			}
		}

		///<summary>Nothing is asked before the delete: the question comes first, and then what stands in the way.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Delete_SaysWhatStandsInTheWay_AfterTheQuestion() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_familyDb.Ben);
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients;
				moduleRig.Kit!.Lists.Documents["/patients/"+_familyDb.Ben.PatNum]=ApiRowValues.ToJson(ApiRowTables.Get<Patient>(),_familyDb.Ben);
				moduleRig.Kit.Lists.Serve(ApiOperations.DeletePatient,call => throw new FakeSetupListsApi.Refusal(409,"in_use","In use.",x => x["Kinds"]=new System.Text.Json.Nodes.JsonArray(
					new System.Text.Json.Nodes.JsonObject { ["Kind"]="Appointments",["Count"]=2 },new System.Text.Json.Nodes.JsonObject { ["Kind"]="Images",["Count"]=3 })),call => "/patients/"+_familyDb.Ben.PatNum);
				try {
					WindowRig.Call(moduleRig.Module,"ToolButDelete_Click");
				}
				finally {
					ApiRouting.FuncIsRoutedOverride=x => false;
				}
				Assert.AreEqual(_familyDb.Ben.PatNum,moduleRig.Shown!.PatNum);
			},form => {
				Press("OK")(form);
				return true;
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"Delete Patient?");
			StringAssert.Contains(listMessages[1],"You cannot delete this patient without first deleting the following data:");
			StringAssert.Contains(listMessages[1],"Appointments");
			StringAssert.Contains(listMessages[1],"Images: 3");
		}
		#endregion Its commands

		#region Merge Patients (READS-SETUP)
		private static string ShowForMerge(long patNum) {
			PatientForMerge patientForMerge=PatientForMerge.Get(patNum);
			return patientForMerge.PatientCur.GetNameFLFormal()+" insurance "+patientForMerge.HasInsurance+" discount plan "+patientForMerge.HasDiscountPlan+" moved "+patientForMerge.CountMoved
				+" fields "+string.Join(",",patientForMerge.ListPatFields.Select(x => x.FieldName+"="+x.FieldValue));
		}

		///<summary>What the API answers for the ones that were chosen.</summary>
		private static void ServeForMerge(ModuleRig moduleRig,Func<long,System.Text.Json.Nodes.JsonObject> funcPatient) {
			moduleRig.Kit!.Lists.Serve(ApiOperations.GetPatientsToMerge,call => new System.Text.Json.Nodes.JsonObject {
				["Patients"]=new System.Text.Json.Nodes.JsonArray(call.Query["PatNums"].Split(',').Select(x => (System.Text.Json.Nodes.JsonNode?)funcPatient(long.Parse(x))).ToArray()) });
		}

		private static System.Text.Json.Nodes.JsonObject MakeForMerge(Patient patient) {
			return new System.Text.Json.Nodes.JsonObject { ["PatNum"]=patient.PatNum,["LName"]=patient.LName??"",["FName"]=patient.FName??"",["MiddleI"]=patient.MiddleI??"",["Preferred"]=patient.Preferred??"",["Title"]=patient.Title??"",
				["Birthdate"]=patient.Birthdate.Year<1880 ? null : patient.Birthdate.ToString("yyyy-MM-dd"),["Gender"]="Unknown",["Age"]=null };
		}

		///<summary>One call for each patient has what the window asked in five questions, and the window refuses the same.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void MergePatients_KnowsTheSameOfEachPatient_FromOneCall() {
			Patient[] arrayPatients=new[] { _familyDb.Anna,_familyDb.Ben,_familyDb.Dora };
			List<string> listMessages=WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				DiscountPlan discountPlan=new DiscountPlan { Description="Synthetic Merge",DefNum=Defs.GetDefsForCategory(DefCat.AdjTypes,true)[0].DefNum,PlanNote="" };
				DiscountPlans.Insert(discountPlan);
				DiscountPlanSubs.Insert(new DiscountPlanSub { DiscountPlanNum=discountPlan.DiscountPlanNum,PatNum=_familyDb.Dora.PatNum });
				try {
					string found=string.Join("\n",arrayPatients.Select(x => ShowForMerge(x.PatNum)));
					StringAssert.Contains(found,"insurance True discount plan False moved 3 fields School=Sample school");
					StringAssert.Contains(found,"insurance False discount plan True moved 1");
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					ServeForMerge(moduleRig,x => MakeForMerge(arrayPatients.First(y => y.PatNum==x)));
					Assert.AreEqual(found,string.Join("\n",arrayPatients.Select(x => ShowForMerge(x.PatNum))));
					using FormPatientMerge formPatientMerge=new FormPatientMerge();
					void Set(string field,Patient patient) => typeof(FormPatientMerge).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(formPatientMerge,PatientForMerge.GetShown(patient.PatNum));
					Set("_patientTo",_familyDb.Anna);
					Set("_patientFrom",_familyDb.Dora);
					typeof(FormPatientMerge).GetMethod("butMerge_Click",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formPatientMerge,new object?[] { null,EventArgs.Empty });
				}
				finally {
					ApiRouting.FuncIsReadRoutedOverride=null;
					ScratchDb.Connect(_dbName);
					DataCore.NonQ("DELETE FROM discountplansub WHERE PatNum="+_familyDb.Dora.PatNum);
				}
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"Cannot merge patients that have both insurance plans and discount plans.");
		}

		///<summary>Whoever is chosen is asked for alone, and comes with the whole birth date, by which the window compares the two, also where the Family module masks it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void MergePatients_WhoIsChosen_ComesWithTheWholeBirthDate() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				string direct=PatientForMerge.GetShown(_familyDb.Anna.PatNum).PatientCur.GetNameFLFormal();
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.FactsOf(_familyDb.Anna).IsBirthdateMasked=true;
				System.Text.Json.Nodes.JsonObject jsonObject=MakeForMerge(_familyDb.Anna);
				ServeForMerge(moduleRig,x => {
					System.Text.Json.Nodes.JsonObject jsonObjectPatient=(System.Text.Json.Nodes.JsonObject)jsonObject.DeepClone();
					jsonObjectPatient["PatNum"]=x;
					return jsonObjectPatient;
				});
				moduleRig.Kit!.TakeRequests();
				PatientForMerge patientForMerge=PatientForMerge.GetShown(_familyDb.Anna.PatNum);
				moduleRig.Kit.AssertRequests("GET /patients/Merge?PatNums="+_familyDb.Anna.PatNum);
				Assert.AreEqual((direct,_familyDb.Anna.Birthdate),(patientForMerge.PatientCur.GetNameFLFormal(),patientForMerge.PatientCur.Birthdate));
				Assert.IsTrue(patientForMerge.IsSamePersonAs(PatientForMerge.GetShown(_familyDb.Clone.PatNum)));
				jsonObject["Birthdate"]="1990-01-02";
				Assert.IsFalse(patientForMerge.IsSamePersonAs(PatientForMerge.GetShown(_familyDb.Clone.PatNum)),"Another birth date.");
				jsonObject["Birthdate"]=null;
				Assert.AreEqual(DateTime.MinValue,PatientForMerge.GetShown(_familyDb.Clone.PatNum).PatientCur.Birthdate,"None is stored.");
				jsonObject.Remove("Birthdate");
				Assert.Throws<ApiException>(() => PatientForMerge.GetShown(_familyDb.Clone.PatNum),"Not told is not none.");
				foreach((int status,string code,string text) in new[] { (409,"patient_deleted","has been deleted"),(403,"clinic_restricted","clinic that you are not authorized for"),
					(503,"audit_unavailable","security log can't be written") })
				{
					moduleRig.Kit.Lists.RefusalNextRead=new FakeSetupListsApi.Refusal(status,code,"Synthetic.");
					StringAssert.Contains(PatientForMerge.GetUserText(Assert.Throws<ApiException>(() => PatientForMerge.GetShown(_familyDb.Anna.PatNum))),text);
				}
			});
		}

		///<summary>The files that stayed behind: the number of the answer; and when the answer leaves it out, staff are told that it is not known. The database is not asked.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void MergePatients_SaysWhatIsKnownOfTheFilesThatStayedBehind() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				ServeForMerge(moduleRig,x => MakeForMerge(x==_familyDb.Dora.PatNum ? _familyDb.Dora : _familyDb.Anna));
				int? countNotMoved=null;
				moduleRig.Kit!.Lists.Serve(ApiOperations.MergePatients,call => {
					System.Text.Json.Nodes.JsonObject jsonObject=new System.Text.Json.Nodes.JsonObject { ["PatNum"]=_familyDb.Anna.PatNum };
					if(countNotMoved!=null) {
						jsonObject["FilesNotMoved"]=countNotMoved;
					}
					return jsonObject;
				});
				Func<ApiArea,bool> funcIsReadRouted=ApiRouting.FuncIsReadRoutedOverride!;
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.TasksCommlog || funcIsReadRouted(x);//the main window, which is not here, hears of the tasks that moved
				ApiPatientMerge.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				string atoZWas=PrefC.GetString(PrefName.AtoZfolderUsed);
				Prefs.UpdateRaw(nameof(PrefName.AtoZfolderUsed),((int)DataStorageType.LocalAtoZ).ToString());
				Cache.Refresh(InvalidType.Prefs);
				try {
					foreach(int? count in new int?[] { null,0,2 }) {
						countNotMoved=count;
						using FormPatientMerge formPatientMerge=new FormPatientMerge();
						typeof(FormPatientMerge).GetField("_patientTo",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(formPatientMerge,PatientForMerge.GetShown(_familyDb.Anna.PatNum));
						typeof(FormPatientMerge).GetField("_patientFrom",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(formPatientMerge,PatientForMerge.GetShown(_familyDb.Dora.PatNum));
						typeof(FormPatientMerge).GetMethod("MergeThroughApi",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formPatientMerge,new object[] { new List<string>(),OpenPmsDentalBusiness.Api.Rows.ShownRecords.ReadNow<Patient>() });
					}
				}
				finally {
					ApiPatientMerge.FuncGetSessionOverride=null;
					ApiRouting.FuncIsReadRoutedOverride=null;
					ScratchDb.Connect(_dbName);
					Prefs.UpdateRaw(nameof(PrefName.AtoZfolderUsed),atoZWas);
					Cache.Refresh(InvalidType.Prefs);
				}
			});
			string shown=string.Join(" | ",listMessages);
			Assert.AreEqual(5,listMessages.Count,shown);
			StringAssert.Contains(listMessages[0],"it is not known whether all files");
			StringAssert.Contains(listMessages[3],"Number of files not copied: 2");
			foreach(int index in new[] { 1,2,4 }) {
				StringAssert.Contains(listMessages[index],"Patients merged successfully.",shown);
			}
		}
		#endregion Merge Patients (READS-SETUP)

		#region Asking and showing
		[TestMethod]
		[Timeout(180000)]
		public void WhileAPatientIsOnTheWay_NothingWorksOnTheOneBefore_AndTheWindowDoesNotWait() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true,isHosted:true);
				moduleRig.Show(_familyDb.Anna);
				moduleRig.ListTold.Clear();
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				moduleRig.Practice!.HoldReads=holdReads;
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				moduleRig.Module.ModuleSelected(_familyDb.Ben.PatNum);
				Assert.IsTrue(stopwatch.ElapsedMilliseconds<5000,"It does not wait for the answer: "+stopwatch.ElapsedMilliseconds);
				Assert.IsNull(moduleRig.Shown,"No command has the patient before any more.");
				Assert.AreEqual(ScreenLoadNoticeKind.Waiting,moduleRig.Notice!.Kind);
				Assert.IsTrue(moduleRig.Notice.Visible);
				Assert.AreEqual(moduleRig.Module.ClientRectangle,moduleRig.Notice.Bounds,"Every click ends on it.");
				Assert.IsTrue(moduleRig.Grid("gridPat").ListGridRows.Count>0,"The old content stays for the moment.");
				moduleRig.Pump(700);
				Assert.AreEqual(ScreenLoadNoticeKind.Loading,moduleRig.Notice.Kind);
				Assert.AreEqual("Loading...",moduleRig.Notice.Text);
				Assert.AreEqual(0,moduleRig.Grid("gridPat").ListGridRows.Count);
				Assert.IsFalse(moduleRig.GetText().Contains("Sampleton",StringComparison.Ordinal));
				Assert.AreEqual(0,moduleRig.ListTold.Count,string.Join(", ",moduleRig.ListTold));
				holdReads.Set();
				moduleRig.WaitShown();
				Assert.IsFalse(moduleRig.Notice.Visible);
				Assert.AreEqual(_familyDb.Ben.PatNum,moduleRig.Shown!.PatNum);
				CollectionAssert.AreEqual(new[] { "refreshed Ben" },moduleRig.ListTold);
				//No answer at all
				moduleRig.Practice.HoldReads=null;
				moduleRig.Practice.IsDown=true;
				moduleRig.Module.ModuleSelected(_familyDb.Anna.PatNum);
				moduleRig.WaitUntil(() => moduleRig.Notice.Text.StartsWith("The patient cannot be shown now.",StringComparison.Ordinal),"the reason");
				Assert.AreEqual(0,moduleRig.Grid("gridPat").ListGridRows.Count);
				moduleRig.Practice.IsDown=false;
				moduleRig.WaitShown();
				Assert.AreEqual(_familyDb.Anna.PatNum,moduleRig.Shown!.PatNum);
			});
		}

		///<summary>Set Guarantor stopped with an error when it was pressed right after a patient was chosen: a click that began before ends on the module though it is covered.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACommandWhileAPatientIsOnTheWay_DoesNothing() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_familyDb.Anna);
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				moduleRig.Practice!.HoldReads=holdReads;
				moduleRig.Module.ModuleSelected(_familyDb.Ben.PatNum);
				Assert.IsNull(moduleRig.Shown);
				moduleRig.TakeCalls();
				List<ODToolBarButton> listButtons=WindowRig.Get<ToolBarOD>(moduleRig.Module,"toolBarMain").Buttons.Cast<ODToolBarButton>().Where(x => x.Tag!=null).ToList();
				Assert.IsTrue(listButtons.Exists(x => x.Tag.ToString()=="Guarantor"));
				Assert.IsTrue(moduleRig.Grid("gridPat").ListGridRows.Count>0,"What was drawn is still there.");
				Assert.IsTrue(HeldCommandsTests.Press(moduleRig.Module)>listButtons.Count);
				Assert.IsNull(moduleRig.Shown);
				Assert.AreEqual("",string.Join(", ",moduleRig.TakeCalls().Where(x => x!="GET /familymodules/"+_familyDb.Ben.PatNum)));
				holdReads.Set();
				moduleRig.WaitShown();
				Assert.AreEqual(_familyDb.Ben.PatNum,moduleRig.Shown!.PatNum);
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
		}

		///<summary>A row of the super family or of the clones is no whole patient: the main window gets the loaded one, once.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SomebodyChosenInTheModule_IsLoadedFirst_AndThenToldToTheMainWindow() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_familyDb.Anna);
				moduleRig.TakeCalls();
				moduleRig.ListTold.Clear();
				GridOD gridOD=moduleRig.Grid("gridSuperFam");
				moduleRig.Click("gridSuperFam",gridOD.ListGridRows.FindIndex(x => ((Patient)x.Tag).PatNum==_familyDb.Dora.PatNum));
				Assert.AreEqual(0,moduleRig.ListTold.Count);
				moduleRig.WaitShown();
				CollectionAssert.AreEqual(new[] { "selected Dora","refreshed Dora" },moduleRig.ListTold);
				CollectionAssert.AreEqual(new[] { "GET /familymodules/"+_familyDb.Dora.PatNum },moduleRig.TakeCalls());
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void RefreshingWhatIsShown_CostsNoCall_AndLeavingAndComingBackIsAnOpening() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients || x==ApiArea.InsuranceSetup;//as when it is switched on: what is saved is told by the API
				moduleRig.Show(_familyDb.Dora);
				moduleRig.TakeCalls();
				moduleRig.Show(_familyDb.Dora);
				Assert.AreEqual(0,moduleRig.TakeCalls().Count);
				moduleRig.Module.ModuleUnselected();
				Assert.IsNull(moduleRig.Shown);
				Assert.AreEqual(0,moduleRig.Grid("gridPat").ListGridRows.Count);
				moduleRig.Show(_familyDb.Dora);
				Assert.AreEqual("",moduleRig.Kit!.Server.GetRequests().Single().GetHeader("Openpms-Background"));
				moduleRig.Module.ModuleSelected(0);
				moduleRig.Pump(300);
				Assert.IsNull(moduleRig.Shown);
				Assert.IsFalse(moduleRig.Notice!.Visible);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ADeletedPatient_IsSaidAndNotShown_AndAnArchivedOneThatIsRefused_LeavesNobody() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_familyDb.Anna);
				moduleRig.ListTold.Clear();
				FamilyFacts familyFacts=moduleRig.FactsOf(_familyDb.Ben);
				familyFacts.Members.First(x => x.PatNum==_familyDb.Ben.PatNum).PatStatus=PatientStatus.Deleted;
				moduleRig.Module.ModuleSelected(_familyDb.Ben.PatNum);
				moduleRig.WaitUntil(() => moduleRig.ListTold.Contains("refreshed nobody"),"nobody");
				CollectionAssert.AreEqual(new[] { "selected nobody","refreshed nobody" },moduleRig.ListTold);
				Assert.IsNull(moduleRig.Shown);
				Assert.IsFalse(moduleRig.Notice!.Visible);
				moduleRig.ListTold.Clear();
				moduleRig.Practice!.CodeRefusal="patient_archived";
				moduleRig.Module.ModuleSelected(_familyDb.Dora.PatNum);
				moduleRig.WaitUntil(() => moduleRig.ListTold.Contains("refreshed nobody"),"nobody");
				CollectionAssert.AreEqual(new[] { "selected nobody","refreshed nobody" },moduleRig.ListTold);
				Assert.IsFalse(moduleRig.Notice.Visible);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"has been deleted by another workstation");
		}

		[TestMethod]
		[Timeout(180000)]
		public void ThePopUps_ComeWithThePatient() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Module.ModuleSelected(_familyDb.Ben.PatNum);
				Assert.IsTrue(moduleRig.Module.IsBringingPopups(_familyDb.Ben.PatNum));
				Assert.IsFalse(moduleRig.Module.IsBringingPopups(_familyDb.Anna.PatNum));
				List<string> listShown=new List<string>();
				moduleRig.Module.WhenPopupsHere(x => listShown.AddRange(x.Select(y => y.Description)));
				Assert.AreEqual(0,listShown.Count);
				moduleRig.WaitShown();
				CollectionAssert.AreEqual(new[] { "Sample pop-up" },listShown);
			});
		}

		///<summary>What the API masked is not on this computer: View asks for it, and the API writes the line of the audit trail.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AMaskedNumberAndBirthDate_AreShownByTheApi_WhenSomebodyViewsThem() {
			WindowRig.Run(() => {
				Prefs.UpdateBool(PrefName.PatientSSNMasked,true);
				Prefs.UpdateBool(PrefName.PatientDOBMasked,true);
				try {
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					moduleRig.FactsOf(_familyDb.Anna).IsSsnMasked=true;
					moduleRig.FactsOf(_familyDb.Anna).IsBirthdateMasked=true;
					moduleRig.Kit!.Lists.Serve(ApiOperations.ShowPatientField,call => (string?)call.Body["Field"]=="SSN" ? new JsonObject { ["SSN"]="123456789" } : new JsonObject { ["Birthdate"]="1984-10-12" });
					moduleRig.Show(_familyDb.Anna);
					Assert.AreEqual("xxx-xx-6789",moduleRig.RowOf("SS#"));
					Assert.AreEqual("xx/xx/xxxx",moduleRig.RowOf("Birthdate"));
					Assert.AreEqual(DateTime.Today.Year-1984-(DateTime.Today<new DateTime(DateTime.Today.Year,10,12) ? 1 : 0),int.Parse(moduleRig.RowOf("Age")));
					ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients;
					foreach((string label,string handler,string shown) in new[] { ("SS#","MenuItemUnmaskSSN_Click","123-45-6789"),("Birthdate","MenuItemUnmaskDOB_Click","10/12/1984") }) {
						GridOD gridOD=moduleRig.Grid("gridPat");
						int row=gridOD.ListGridRows.FindIndex(x => x.Cells[0].Text==label);
						int y=Enumerable.Range(0,5000).First(z => gridOD.PointToRow(z)==row);
						typeof(ControlFamily).GetField("_pointLastClicked",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(moduleRig.Module,new Point(5,y));
						typeof(ControlFamily).GetMethod(handler,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(moduleRig.Module,new object?[] { null,EventArgs.Empty });
						Assert.AreEqual(shown,moduleRig.RowOf(label));
						Assert.AreEqual("FamilyModule",(string?)moduleRig.Kit.GetBody()["Place"]);
					}
				}
				finally {
					ScratchDb.Connect(_dbName);
					Prefs.UpdateBool(PrefName.PatientSSNMasked,false);
					Prefs.UpdateBool(PrefName.PatientDOBMasked,false);
				}
			});
		}
		#endregion Asking and showing

		#region Add Family
		///<summary>Two people and their insurance, from the window's opening to its end: the names that are there already, the family in one save, the insurance in another. Everything is switched on, and
		///no question goes to the database.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void AddFamily_IsSavedWithItsInsurance_AndAsksTheDatabaseNothing() {
			List<string> listMessages=WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				Cache.Refresh(InvalidType.AllLocal);
				using PatientsKit patientsKit=new PatientsKit();
				Security.CurUser=null;//the kit's is not in the database
				Cache.Refresh(InvalidType.Security);
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
				Patient patientHead=PatientsKit.MakePatient(90);
				Patient patientChild=PatientsKit.MakePatient(91);
				patientHead.Guarantor=90;
				patientChild.Guarantor=90;
				List<JsonObject> listSearches=patientsKit.Serve(ApiOperations.SearchPatients,new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["PatNum"]=17,["LName"]="Example",["FName"]="Robin",["PatStatus"]="Patient",
					["Birthdate"]="1950-01-02",["Guarantor"]=17 }),["HasMore"]=false,["ServerDateTime"]="2026-03-04T10:00:00-08:00" });
				List<JsonObject> listFamilies=patientsKit.Serve(ApiOperations.AddFamily,new JsonObject { ["Guarantor"]=90,["SuperFamily"]=null,
					["Members"]=new JsonArray(PatientsKit.ToJson(patientHead),PatientsKit.ToJson(patientChild)) });
				List<JsonObject> listCovers=patientsKit.Serve(ApiOperations.CoverPatients,JsonNode.Parse(
					"{\"CarrierNum\":3,\"InsSubNum\":7,\"IsCarrierCreated\":true,\"IsInsSubCreated\":true,\"IsPlanCreated\":true,\"PatPlanNums\":[31,32],\"PlanNum\":5}"));
				ApiRouting.FuncIsRoutedOverride=x => true;
				ApiRouting.FuncIsReadRoutedOverride=x => true;
				try {
					using DatabaseGuard.Scope scope=DatabaseGuard.On();
					FrmPatientAddAll frmPatientAddAll=new FrmPatientAddAll();
					T Get<T>(string name) => (T)frmPatientAddAll.FindName(name);
					void Type(string name,string text) => Get<WpfControls.UI.TextBox>(name).Text=text;
					void TypeDate(string name,DateTime date) => Get<WpfControls.UI.TextVDate>(name).Text=date.ToShortDateString();
					WpfGalleryKit.RaiseLoad(frmPatientAddAll);
					Type("textLName1","Example");
					Type("textFName1","Robin");
					TypeDate("textBirthdate1",new DateTime(1986,5,6));
					Type("textLName2","Example");
					Type("textFName2","Kim");
					TypeDate("textBirthdate2",new DateTime(2018,5,6));
					Get<WpfControls.UI.ComboBox>("comboSubscriber1").SelectedIndex=1;
					Type("textSubscriberID1","EX-555");
					Type("textCarrier1","Example Family Plan");
					Get<WpfControls.UI.CheckBox>("checkInsOne1").Checked=true;
					Get<WpfControls.UI.CheckBox>("checkInsOne2").Checked=true;
					typeof(FrmPatientAddAll).GetMethod("butSave_Click",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmPatientAddAll,new object[] { frmPatientAddAll,EventArgs.Empty });
					Assert.AreEqual("",string.Join("\n",scope.Refusals.Where(x => !x.Contains(nameof(FakeDatabaseRows),StringComparison.Ordinal))),"But for the stand-in, which makes its rows of the scratch database.");
					Assert.AreEqual((true,90L),(frmPatientAddAll.IsDialogOK,frmPatientAddAll.PatNumSelected));
				}
				finally {
					ApiRouting.FuncIsReadRoutedOverride=null;
				}
				Assert.AreEqual("Robin,Kim",string.Join(",",listSearches.Select(x => (string?)x["FName"])));
				Assert.AreEqual("Robin,Kim",string.Join(",",listFamilies.Single()["Members"]!.AsArray().Select(x => (string?)x!["FName"])));
				Assert.AreEqual((90L,2),((long)listCovers.Single()["Subscriber"]!,listCovers.Single()["Patients"]!.AsArray().Count));
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"Done");
		}

		///<summary>A member with something typed but no whole name was left out without a word. The window fills in the last name, which alone is nobody.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void AddFamily_AMemberWithoutAWholeName_IsSaid_AndNothingIsSaved() {
			List<JsonObject> listFamilies=new List<JsonObject>();
			List<string> listMessages=WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				Cache.Refresh(InvalidType.AllLocal);
				using PatientsKit patientsKit=new PatientsKit();
				Security.CurUser=null;
				Cache.Refresh(InvalidType.Security);
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
				listFamilies=patientsKit.Serve(ApiOperations.AddFamily,new JsonObject());
				FrmPatientAddAll frmPatientAddAll=new FrmPatientAddAll();
				T Get<T>(string name) => (T)frmPatientAddAll.FindName(name);
				WpfGalleryKit.RaiseLoad(frmPatientAddAll);
				Get<WpfControls.UI.TextBox>("textLName1").Text="Example";
				Get<WpfControls.UI.TextBox>("textFName1").Text="Robin";
				Get<WpfControls.UI.TextBox>("textLName2").Text="Example";
				Get<WpfControls.UI.TextVDate>("textBirthdate3").Text=new DateTime(2018,5,6).ToShortDateString();
				typeof(FrmPatientAddAll).GetMethod("butSave_Click",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmPatientAddAll,new object[] { frmPatientAddAll,EventArgs.Empty });
				Assert.IsFalse(frmPatientAddAll.IsDialogOK);
			});
			StringAssert.Contains(listMessages.Single(),"Patient 3 would not be added");
			Assert.AreEqual(0,listFamilies.Count);
		}

		///<summary>What has to be read is read before the family is saved: a read without an answer afterwards left the window open, and Save added the family a second time.</summary>
		[TestMethod]
		public void AddFamily_ReadsThePickedPlans_BeforeItSaves() {
			string text=System.IO.File.ReadAllText(System.IO.Path.Combine(ApiAreaTests.FindRepoRoot(),"WpfControlsOD","Frms","FrmPatientAddAll.xaml.cs"));
			int indexSave=text.IndexOf("Patients.AddFamily(",StringComparison.Ordinal);
			int indexRead=text.IndexOf("isPlanAsTyped1=IsPlanAsTyped(",StringComparison.Ordinal);
			Assert.IsTrue(indexRead>0 && indexRead<indexSave);
			foreach(string read in new[] { "Carriers.GetName(","Employers.GetName(" }) {
				Assert.AreEqual(-1,text.IndexOf(read,indexSave,StringComparison.Ordinal),read);
			}
		}
		#endregion Add Family

		#region The module's own faults (port note, part D), with the database
		///<summary>D2: it was dropped by what was read for the patient before, so the message came when staff left the patient, and until then both were shown.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ADiscountPlanBesideInsurance_IsDropped_BeforeThePatientIsShown() {
			DiscountPlan discountPlan=new DiscountPlan { Description="Synthetic Discount",DefNum=Defs.GetDefsForCategory(DefCat.AdjTypes,true)[0].DefNum,PlanNote="" };
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				DiscountPlans.Insert(discountPlan);
				DiscountPlanSubs.Insert(new DiscountPlanSub { DiscountPlanNum=discountPlan.DiscountPlanNum,PatNum=_familyDb.Anna.PatNum });
				moduleRig.Show(_familyDb.Anna);
				Assert.IsNull(DiscountPlanSubs.GetSubForPat(_familyDb.Anna.PatNum));
				StringAssert.Contains(moduleRig.GetText(),"Fictional Dental");
				Assert.IsFalse(moduleRig.GetText().Contains("Synthetic Discount",StringComparison.Ordinal));
				moduleRig.Show(_familyDb.Ben);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>A coverage whose subscription is gone: the double click stopped with an error.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ADoubleClickOnInsurance_WhoseSubscriptionIsGone_SaysSo() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				moduleRig.Show(_familyDb.Anna);
				OpenPmsDentalBusiness.PatPlan patPlan=PatPlans.Refresh(_familyDb.Anna.PatNum)[0];
				DataCore.NonQ("UPDATE patplan SET InsSubNum=987654 WHERE PatPlanNum="+POut.Long(patPlan.PatPlanNum));//as when it is changed while the module is open
				try {
					typeof(ControlFamily).GetMethod("gridIns_CellDoubleClick",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(moduleRig.Module,new object[] { moduleRig.Grid("gridIns"),new ODGridClickEventArgs(2,0,MouseButtons.Left) });
				}
				finally {
					DataCore.NonQ("UPDATE patplan SET InsSubNum="+POut.Long(patPlan.InsSubNum)+" WHERE PatPlanNum="+POut.Long(patPlan.PatPlanNum));
				}
			});//column 1 is her pending insurance
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"no longer exists");
		}

		[System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="PostMessageW")]
		private static extern bool PostMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);

		private static void PressMouse(Control control,Point point) {
			const int WM_LBUTTONDOWN=0x0201;
			Assert.IsTrue(PostMessage(control.Handle,WM_LBUTTONDOWN,new IntPtr(1),new IntPtr((point.Y<<16)|(point.X&0xFFFF))));
			Application.DoEvents();
		}

		///<summary>A double click on another family member: the first click chooses them, and the second falls on what lies over the module while they are on the way. Edit Patient opens once they are shown, as it did when the
		///window waited for them. It is forgotten when somebody else is chosen, the module is left, or no answer comes; and it needs the right to edit patients.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void ADoubleClickOnAnotherFamilyMember_OpensEditPatient_OnceTheyAreShown() {
			foreach((string what,int count) in new[] { ("",1),("another place",0),("somebody else is chosen",0),("the module is left",0),("no answer",0),("a double click after there was no answer",0),("another window is open",0),("no right",0) }) {
				int countWindows=0;
				List<string> listMessages=WindowRig.Run(() => {
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					if(what=="no right") {
						Security.CurUser=new Userod { UserNum=987654,UserName="Synthetic" };//in no user group
					}
					moduleRig.Show(_familyDb.Anna);
					using ManualResetEventSlim holdReads=new ManualResetEventSlim();
					moduleRig.Practice!.HoldReads=holdReads;
					GridOD grid=moduleRig.Grid("gridFamily");
					int row=grid.ListGridRows.FindIndex(x => ((Patient)x.Tag).PatNum==_familyDb.Ben.PatNum);
					Point point=new Point(30,Enumerable.Range(0,grid.Height).First(y => grid.PointToRow(y)==row)+3);
					PressMouse(grid,point);
					grid.SetSelected(row,true);
					moduleRig.Click("gridFamily",row);//what Windows makes of the press and the release, for a window that is on the screen
					Assert.IsNull(moduleRig.Shown);
					Point pointSecond=moduleRig.Notice!.PointToClient(grid.PointToScreen(point));
					pointSecond.Offset(what=="another place" ? 50 : 0,0);
					PressMouse(moduleRig.Notice,pointSecond);
					Assert.AreEqual(0,countWindows,"Not before they are shown.");
					if(what=="somebody else is chosen") {
						moduleRig.Module.ModuleSelected(_familyDb.Dora.PatNum);
					}
					if(what=="the module is left") {
						moduleRig.Module.ModuleUnselected();
						moduleRig.Module.ModuleSelected(_familyDb.Ben.PatNum);
					}
					if(what=="another window is open") {
						moduleRig.Module.FindForm()!.Enabled=false;//as by a window that waits
					}
					if(what=="no answer" || what=="a double click after there was no answer") {
						moduleRig.Practice.IsDown=true;
						holdReads.Set();
						moduleRig.WaitUntil(() => moduleRig.Notice.Text.StartsWith("The patient cannot be shown now.",StringComparison.Ordinal),"the reason");
						if(what!="no answer") {
							PressMouse(grid,point);
							PressMouse(moduleRig.Notice,moduleRig.Notice.PointToClient(grid.PointToScreen(point)));
						}
						moduleRig.Practice.IsDown=false;
					}
					holdReads.Set();
					moduleRig.WaitShown();
					moduleRig.Pump(500);
					Assert.AreEqual(what=="somebody else is chosen" ? _familyDb.Dora.PatNum : _familyDb.Ben.PatNum,moduleRig.Shown!.PatNum,what);
				},form => {
					countWindows+=form is FormPatientEdit ? 1 : 0;
					return false;
				});
				Assert.AreEqual(count,countWindows,what+": "+string.Join(" | ",listMessages));
				if(what=="no right") {
					Assert.IsTrue(listMessages.Exists(x => x.Contains("Not authorized",StringComparison.Ordinal)),string.Join(" | ",listMessages));
				}
			}
		}

		[TestMethod]
		public void TwoPresses_AreADoubleClick_ByTheSettingsOfTheMouse() {
			Point point=new Point(100,100);
			int ms=SystemInformation.DoubleClickTime;
			Assert.IsTrue(SecondClick.IsDoubleClick(1000,point,1000+ms,point));
			Assert.IsFalse(SecondClick.IsDoubleClick(1000,point,1001+ms,point),"too late");
			Assert.IsFalse(SecondClick.IsDoubleClick(1000,point,999,point),"before it");
			Assert.IsTrue(SecondClick.IsDoubleClick(int.MaxValue-10,point,int.MinValue+10,point),"the clock began again");
			Assert.IsFalse(SecondClick.IsDoubleClick(1000,point,1010,new Point(100+SystemInformation.DoubleClickSize.Width,100)),"another place");
		}

		///<summary>With nobody in the module, or the next patient on the way, there is nobody to edit.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WithNobody_ADoubleClickOpensNothing() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				moduleRig.Show(_familyDb.Anna);
				typeof(ControlFamily).GetField("_patient",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(moduleRig.Module,null);
				foreach((string name,string grid) in new[] { ("gridFamily_CellDoubleClick","gridFamily"),("gridPat_CellDoubleClick","gridPat") }) {
					typeof(ControlFamily).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(moduleRig.Module,new object[] { moduleRig.Grid(grid),new ODGridClickEventArgs(0,0,MouseButtons.Left) });
				}
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>The module ended with an error for a patient whose coverage names a subscription that is gone.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACoverage_WhoseSubscriptionIsGone_IsBlank_AndTheModuleComes() {
			WindowRig.Run(() => {
				OpenPmsDentalBusiness.PatPlan patPlan=PatPlans.Refresh(_familyDb.Anna.PatNum)[0];
				DataCore.NonQ("UPDATE patplan SET InsSubNum=987654 WHERE PatPlanNum="+POut.Long(patPlan.PatPlanNum));
				try {
					using ModuleRig moduleRig=new ModuleRig(isApi:false);
					moduleRig.Show(_familyDb.Anna);
					Assert.IsTrue(moduleRig.Grid("gridIns").ListGridRows.Count>0);
				}
				finally {
					DataCore.NonQ("UPDATE patplan SET InsSubNum="+POut.Long(patPlan.InsSubNum)+" WHERE PatPlanNum="+POut.Long(patPlan.PatPlanNum));
				}
			});
		}

		///<summary>D3: the first row is no guardian.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheGuardians_DoNotBeginWithAComma() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				moduleRig.Show(_familyDb.Ben);
				string guardians=moduleRig.RowOf("Guardians");
				Assert.IsTrue(guardians.StartsWith("Olga",StringComparison.Ordinal),guardians);
			});
		}

		///<summary>D5, and a head whose chart is gone: the screen comes all the same.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AFieldWithoutItsDefinition_AndASuperFamilyWithoutItsHead_DoNotStopTheScreen() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				moduleRig.Show(_familyDb.Anna);
				StringAssert.Contains(moduleRig.GetText(),"Sample old value");
				Patient patient=Patients.GetPat(_familyDb.Dora.PatNum);
				Patient patientOld=patient.Copy();
				patient.SuperFamily=987654321;
				Patients.Update(patient,patientOld);
				try {
					moduleRig.Show(patient);
					Assert.AreEqual("",moduleRig.RowOf("Super Head"));
				}
				finally {
					Patients.Update(patientOld,patient);
				}
			});
		}

		///<summary>The head's chart is gone: Disband ended in an error before its question.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Disband_AsksAlsoWhenTheHeadOfTheSuperFamilyIsGone() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				moduleRig.Show(_familyDb.Dora);
				WindowRig.Call(moduleRig.Module,"ToolButDisbandSuper_Click");//closed: Cancel
				Patient patient=Patients.GetPat(_familyDb.Dora.PatNum);
				Patient patientOld=patient.Copy();
				patient.SuperFamily=987654321;
				Patients.Update(patient,patientOld);
				try {
					moduleRig.Show(patient);
					WindowRig.Call(moduleRig.Module,"ToolButDisbandSuper_Click");
					Assert.AreEqual(987654321,Patients.GetPat(patient.PatNum).SuperFamily,"Nobody said yes.");
				}
				finally {
					Patients.Update(patientOld,patient);
				}
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"in the super family of Anna Sampleton?");
			StringAssert.Contains(listMessages[1],"The head of this super family no longer exists.");
		}

		///<summary>A clone's specialty was deleted from the definitions: the module stopped while it was drawn.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AClone_WhoseSpecialtyIsGone_DoesNotStopTheScreen() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:false);
				moduleRig.Show(_familyDb.Anna);
				string GetSpecialty() => moduleRig.Grid("gridPatientClones").ListGridRows.Single(x => ((Patient)x.Tag).PatNum==_familyDb.Clone.PatNum).Cells.Last().Text;
				Assert.AreEqual("Ortho",GetSpecialty());
				string where=" WHERE FKey="+_familyDb.Clone.PatNum+" AND LinkType="+(int)DefLinkType.Patient;
				string defNum=DataCore.GetScalar("SELECT DefNum FROM deflink"+where);
				DataCore.NonQ("UPDATE deflink SET DefNum=987654321"+where);
				try {
					moduleRig.Show(_familyDb.Anna);
					Assert.AreEqual("",GetSpecialty());
				}
				finally {
					DataCore.NonQ("UPDATE deflink SET DefNum="+defNum+where);
				}
			});
		}

		///<summary>Remove and Disband of a super family stayed on for a patient who is in none, when one who is in one was shown before, and did nothing.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void RemoveAndDisband_AreOnOnlyForAPatientInASuperFamily_BothWays() {
			foreach(bool isApi in new[] { false,true }) {
				WindowRig.Run(() => {
					using ModuleRig moduleRig=new ModuleRig(isApi);
					string GetOn() => string.Join(",",WindowRig.Get<ToolBarOD>(moduleRig.Module,"toolBarMain").Buttons.Cast<ODToolBarButton>()
						.Where(x => x.Enabled && (x.Tag?.ToString()??"").EndsWith("Super",StringComparison.Ordinal)).Select(x => x.Tag));
					foreach((Patient patient,string on) in new[] { (_familyDb.Dora,"AddSuper,RemoveSuper,DisbandSuper"),(_familyDb.Olga,"AddSuper"),(_familyDb.Ben,"AddSuper,RemoveSuper,DisbandSuper") }) {
						moduleRig.Show(patient);
						Assert.AreEqual(on,GetOn(),patient.FName+(isApi ? ", API" : ", database"));
					}
				});
			}
		}

		///<summary>A patient field of the kind Pick List with a value that the list does not have any more: the window showed nothing chosen, and Clear and Save left the value as it was.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void APickListValueThatIsNotInTheListAnyMore_IsShown_StaysWithSave_AndCanBeCleared() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				ApiRouting.FuncIsRoutedOverride=x => false;
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
				PatFieldDef patFieldDef=new PatFieldDef { FieldName="Shade",FieldType=PatFieldType.PickList };
				patFieldDef.PatFieldDefNum=OpenPmsDentalBusiness.Crud.PatFieldDefCrud.Insert(patFieldDef);
				foreach(string name in new[] { "Light","Dark" }) {
					OpenPmsDentalBusiness.Crud.PatFieldPickItemCrud.Insert(new PatFieldPickItem { PatFieldDefNum=patFieldDef.PatFieldDefNum,Name=name,Abbreviation="" });
				}
				Cache.Refresh(InvalidType.PatFields);
				string where=" WHERE PatNum="+_familyDb.Ben.PatNum+" AND FieldName='Shade'";
				string GetStored() => DataCore.GetScalar("SELECT COALESCE(GROUP_CONCAT(FieldValue),'none') FROM patfield"+where);
				try {
					OpenPmsDentalBusiness.Crud.PatFieldCrud.Insert(new PatField { PatNum=_familyDb.Ben.PatNum,FieldName="Shade",FieldValue="Medium" });
					FormPatFieldPickEdit Open() {
						FormPatFieldPickEdit formPatFieldPickEdit=new FormPatFieldPickEdit(PatFields.Refresh(_familyDb.Ben.PatNum).Single(x => x.FieldName=="Shade"));
						WindowRig.Call(formPatFieldPickEdit,"FormPatFieldPickEdit_Load");
						return formPatFieldPickEdit;
					}
					using(FormPatFieldPickEdit formPatFieldPickEdit=Open()) {
						Assert.AreEqual("Medium",(WindowRig.Get<OpenPmsDental.UI.ListBox>(formPatFieldPickEdit,"listBoxPick").SelectedItem as PatFieldPickItem)?.Name);
						WindowRig.Call(formPatFieldPickEdit,"butSave_Click");
						Assert.AreEqual("Medium",GetStored(),"Nothing was changed.");
					}
					using(FormPatFieldPickEdit formPatFieldPickEdit=Open()) {
						WindowRig.Get<OpenPmsDental.UI.ListBox>(formPatFieldPickEdit,"listBoxPick").SelectedItem="Dark";
						WindowRig.Call(formPatFieldPickEdit,"butSave_Click");
						Assert.AreEqual("Dark",GetStored());
					}
					DataCore.NonQ("UPDATE patfield SET FieldValue='Medium'"+where);
					using(FormPatFieldPickEdit formPatFieldPickEdit=Open()) {
						WindowRig.Call(formPatFieldPickEdit,"butClear_Click");
						WindowRig.Call(formPatFieldPickEdit,"butSave_Click");
						Assert.AreEqual("none",GetStored(),"Cleared.");
					}
				}
				finally {
					DataCore.NonQ("DELETE FROM patfield"+where);
					DataCore.NonQ("DELETE FROM patfieldpickitem WHERE PatFieldDefNum="+patFieldDef.PatFieldDefNum);
					DataCore.NonQ("DELETE FROM patfielddef WHERE PatFieldDefNum="+patFieldDef.PatFieldDefNum);
					Cache.Refresh(InvalidType.PatFields);
				}
			});
		}

		///<summary>A patient field of the kind Checkbox showed an X for every stored value, also for one that its own window shows as not checked.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACheckboxField_ShowsAnX_OnlyWhenItIsChecked() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				long patFieldDefNum=OpenPmsDentalBusiness.Crud.PatFieldDefCrud.Insert(new PatFieldDef { FieldName="Glasses",FieldType=PatFieldType.Checkbox });
				Cache.Refresh(InvalidType.PatFields);
				try {
					foreach((string value,string shown) in new[] { ("1","X"),("0",""),("",""),("False","") }) {
						using GridOD gridOD=new GridOD();
						gridOD.BeginUpdate();
						PatField patField=new PatField { PatNum=_familyDb.Ben.PatNum,FieldName="Glasses",FieldValue=value };
						PatFieldL.AddPatFieldsToGrid(gridOD,new List<PatField> { patField },FieldLocations.Family);
						Assert.AreEqual(shown,gridOD.ListGridRows.Single(x => x.Cells[0].Text=="Glasses").Cells[1].Text,"Stored: "+value);
						using FormPatFieldCheckEdit formPatFieldCheckEdit=new FormPatFieldCheckEdit(patField);
						WindowRig.Call(formPatFieldCheckEdit,"FormPatFieldCheckEdit_Load");
						Assert.AreEqual(shown!="",WindowRig.Get<OpenPmsDental.UI.CheckBox>(formPatFieldCheckEdit,"checkFieldValue").Checked,"The window, stored: "+value);
					}
				}
				finally {
					DataCore.NonQ("DELETE FROM patfielddef WHERE PatFieldDefNum="+patFieldDefNum);
					Cache.Refresh(InvalidType.PatFields);
				}
			});
		}
		#endregion The module's own faults (port note, part D), with the database
	}
}
