// READS-IMAGES (docs/port-notes/READS-IMAGES.md, part 4; docs/specs/api-reads.md, sections 4 and 15): the Images module read through the OpenPMS API, compared with the same patient read from the scratch
// database: the list, each image, a mount, a note and signature, the toolbars and the pictures; what it asks for and when; and what it shows when there is no answer. Its windows: Image Info, and those in which
// an image is chosen. Opt-in pictures at 100% and 150%: OPMS_IMAGES_GALLERY names the folder. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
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
using OpenPmsDentalBusiness.Api.ImagesArea;
using Document=OpenPmsDentalBusiness.Document;
using ImageSelector=WpfControls.UI.ImageSelector;
using ToolBarButton=WpfControls.UI.ToolBarButton;
using DrawingsOfDb=OpenPmsDentalBusiness.ImageDraws;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ImagesModuleTests {
		private const string VARIABLE_FOLDER="OPMS_IMAGES_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static string _dbName="";
		private string _folderTemp="";
		private ImagesDb _imagesDb=null!;

		#region The practice
		///<summary>One database, in which each test has patients, categories and a folder of its own: several change them.</summary>
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			if(ScratchDb.GetSkipReason()!=null) {
				return;
			}
			ClearPrefs();
			_dbName=ScratchDb.NewName();
			ScratchDb.Create(_dbName);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_dbName!="") {
				ScratchDb.Drop(_dbName);
			}
		}

		///<summary>The tests without a database may have filled it with a few values.</summary>
		private static void ClearPrefs() {
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_dbName=="") {
				Assert.Inconclusive(ScratchDb.GetSkipReason()??"No database.");
			}
			ClearPrefs();
			_folderTemp=Directory.CreateTempSubdirectory("OpmsImages").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Connect(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_imagesDb=new ImagesDb(Path.Combine(_folderTemp,"Images"));
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			if(_folderTemp!="") {
				LocalWindowSizes.PathOverride=null;
				GC.Collect();
				GC.WaitForPendingFinalizers();//a bitmap can hold its file
				ODFileDelete(_folderTemp);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		private static void ODFileDelete(string folder) {
			for(int i=0;;i++) {
				try {
					Directory.Delete(folder,recursive:true);
					return;
				}
				catch(IOException) when(i<20) {
					Thread.Sleep(100);
				}
				catch(UnauthorizedAccessException) when(i<20) {
					Thread.Sleep(100);
				}
			}
		}
		#endregion The practice

		#region The rig
		///<summary>The practice as the program reads it: from the database, or through the stand-in.</summary>
		private class ReadingRig:IDisposable {
			protected readonly bool IsApi;
			private readonly SynchronizationContext? _synchronizationContextWas=SynchronizationContext.Current;
			public readonly PatientsKit? Kit;
			public readonly ImagesPractice? Practice;

			public ReadingRig(ImagesModuleTests imagesModuleTests,bool isApi) {
				IsApi=isApi;
				WindowsFormsSynchronizationContext.AutoInstall=false;//what an await comes back to, as inside the program's own message loop
				SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
				ScratchDb.Connect(_dbName);
				if(isApi) {
					Kit=new PatientsKit();
					ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Images;
					Practice=new ImagesPractice(Kit.Server,imagesModuleTests._imagesDb.Read);
					byte[] bytesSmall=ImagesDb.MakePicture(100,100,Color.Teal);
					ImagesFacts imagesFacts=imagesModuleTests._imagesDb.Read();
					imagesFacts.Documents.ForEach(x => Practice.DictSmall["D"+x.DocNum]=bytesSmall);//or the program would make them, with a question for each
					imagesFacts.Mounts.ForEach(x => Practice.DictSmall["M"+x.MountNum]=bytesSmall);
					ApiEventStream apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
					apiEventStream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.Now),out _);
					Stream=apiEventStream;
					ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(apiEventStream);
					PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
				}
				Security.CurUser=null;//the kit's is not in the database
				Cache.Refresh(InvalidType.Security);
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
			}

			protected ApiEventStream? Stream { get; }

			public static void WaitUntil(Func<bool> func,string what) {
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
				while(!func()) {
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what);
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			public static void Pump(int ms) {
				DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
				while(DateTime.Now<dateTimeEnd) {
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			///<summary>"METHOD path?query" since the last call, without the small pictures; "(again)" for a read that is no opening.</summary>
			public List<string> TakeCalls(bool isWithSmall=false) {
				List<string> listCalls=Kit!.Server.GetRequests().Where(x => isWithSmall || !x.PathAndQuery.Contains("/Thumbnail",StringComparison.Ordinal))
					.Select(x => x.Method+" "+Uri.UnescapeDataString(x.PathAndQuery.Substring("/api/v1".Length))+(x.GetHeader("Openpms-Background")=="" ? "" : " (again)")).ToList();
				Kit.Server.ClearRequests();
				return listCalls;
			}

			public virtual void Dispose() {
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				Kit?.Dispose();
				Stream?.Dispose();
				SynchronizationContext.SetSynchronizationContext(_synchronizationContextWas);
			}
		}

		///<summary>The module in a window far off the screen.</summary>
		private sealed class ModuleRig:ReadingRig {
			private readonly Form _form;
			public readonly ControlImages Module=new ControlImages { Dock=DockStyle.Fill };

			///<summary>isHosted: in a window of the program, which gives the module its scale, as the main window does.</summary>
			public ModuleRig(ImagesModuleTests imagesModuleTests,bool isApi,bool isHosted=false):base(imagesModuleTests,isApi) {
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

			private object? GetField(string field) => typeof(ControlImages).GetField(field,FLAGS)!.GetValue(Module);

			public Patient? Patient_ => (Patient?)GetField("_patient");
			public ImageSelector Selector => (ImageSelector)GetField("imageSelector")!;
			public ControlImageDisplay? Display => (ControlImageDisplay?)typeof(ControlImages).GetMethod("GetControlImageDisplaySelected",FLAGS)!.Invoke(Module,null);
			public ApiScreen<ImagesModuleQuestion,ImagesModuleData>? Screen => (ApiScreen<ImagesModuleQuestion,ImagesModuleData>?)GetField("_apiScreenImages");
			public ScreenNoticePanel? Notice => (ScreenNoticePanel?)GetField("_screenNoticePanel");
			public ScreenNoticePanel? NoticeOfImage => (ScreenNoticePanel?)typeof(ControlImageDisplay).GetField("_screenNoticePanel",FLAGS)!.GetValue(Display);

			public void WaitShown() {
				if(IsApi) {
					WaitUntil(() => Screen?.IsCurrent==true,"the list");
				}
				WaitUntil(() => Display==null || !Display.IsLoadingPictures && (!IsApi || Display.GetNodeTypeAndKey().NodeType==EnumImageNodeType.None || Display.ViewShown!=null),"the image");
				Pump(150);
			}

			public void Show(Patient patient) {
				Module.ModuleSelected(patient.PatNum);
				WaitShown();
			}

			public void Select(long docNum,long mountNum=0) {
				Module.SelectTreeNode1(docNum>0 ? new NodeTypeAndKey(EnumImageNodeType.Document,docNum) : new NodeTypeAndKey(EnumImageNodeType.Mount,mountNum));
				if(IsApi) {
					WaitUntil(() => Display?.ViewShown!=null && !Display.IsLoadingPictures && (Display.IsDocumentShowing() || Display.IsMountShowing()),"the image "+docNum+" or mount "+mountNum);
				}
				WaitShown();
			}

			///<summary>As another computer does it, and the API tells it.</summary>
			public void Happens(string type,long patNum,string command) {
				DataCore.NonQ(command);
				ApiEvent apiEvent=new ApiEvent { EventNum=Practice!.Change(),Type=type,PatNum=patNum };
				Assert.IsTrue(Stream!.History.Add(apiEvent,out _));
				foreach(IApiEventFollower apiEventFollower in new object?[] { Screen?.Saved,Display?.ViewSaved }.OfType<IApiEventFollower>()) {
					apiEventFollower.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
				}
			}

			///<summary>Each line of the list, what is selected, the toolbars, the title, and the note with its signature.</summary>
			public string GetText() {
				List<string> listLines=new List<string>();
				foreach(object nodeObjTag in ((IEnumerable)typeof(ImageSelector).GetField("_listNodeObjTags",FLAGS)!.GetValue(Selector)!).Cast<object>()) {
					object? Get(string field) => nodeObjTag.GetType().GetField(field)!.GetValue(nodeObjTag);
					listLines.Add(Get("NodeType")+" "+Get("DocNum")+" "+Get("MountNum")+" "+Get("DocCategory")+" "+((DateTime)Get("DateCreated")!).ToString("yyyy-MM-dd")+" "+Get("ImgType")+" "+Get("CountInCategory")
						+" "+Get("IconShow")+" "+Get("Description"));
				}
				listLines.Add("selected: "+Selector.GetSelectedType()+" "+Selector.GetSelectedKey());
				System.Windows.Controls.Panel stackPanel=(System.Windows.Controls.Panel)typeof(WpfControls.UI.ToolBar).GetField("stackPanel",FLAGS)!.GetValue(GetField("toolBarMain"))!;
				listLines.Add("toolbar: "+string.Join(" | ",stackPanel.Children.OfType<ToolBarButton>().Select(x => x.Text+(x.IsEnabled ? "" : " (off)"))));
				listLines.Add("paint: "+string.Join(" | ",((ToolBarOD)GetField("toolBarPaint")!).Buttons.Cast<ODToolBarButton>().Select(x => x.Tag+(x.Enabled ? "" : " (off)"))));
				listLines.Add("title: "+((Control)GetField("controlImageDock")!).Text);
				bool isNote=((Control)GetField("panelNote")!).Visible;
				listLines.Add("note: "+(isNote ? ((Control)GetField("textNote")!).Text+(((Control)GetField("labelInvalidSig")!).Visible ? " (invalid signature)" : "") : "none"));
				return string.Join("\n",listLines);
			}

			public Form Window => _form;

			public Bitmap Draw() {
				Control control=Display!;
				Bitmap bitmap=new Bitmap(control.Width,control.Height);
				control.DrawToBitmap(bitmap,new Rectangle(Point.Empty,control.Size));
				return bitmap;
			}

			public bool IsListed(long docNum,long mountNum=0) {
				return Selector.GetRow(docNum>0 ? EnumImageNodeType.Document : EnumImageNodeType.Mount,docNum>0 ? docNum : mountNum)!=null;
			}

			public override void Dispose() {
				_form.Dispose();
				base.Dispose();
			}
		}

		private static string Compare(Bitmap bitmapA,Bitmap bitmapB) {
			if(bitmapA.Size!=bitmapB.Size) {
				return bitmapA.Size+" and "+bitmapB.Size;
			}
			int count=0;
			for(int y=0;y<bitmapA.Height;y++) {
				for(int x=0;x<bitmapA.Width;x++) {
					count+=bitmapA.GetPixel(x,y)==bitmapB.GetPixel(x,y) ? 0 : 1;
				}
			}
			return count==0 ? "" : count+" pixels differ";
		}

		private static int CountColors(Bitmap bitmap) {
			HashSet<int> hashSet=new HashSet<int>();
			for(int y=0;y<bitmap.Height;y+=3) {
				for(int x=0;x<bitmap.Width;x+=3) {
					hashSet.Add(bitmap.GetPixel(x,y).ToArgb());
				}
			}
			return hashSet.Count;
		}
		#endregion The rig

		#region Both ways
		///<summary>The whole list with the hidden category, and every kind of image.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void TheListAndEachImage_LookTheSame_FromTheDatabase_AndFromTheApi() {
			(string name,long docNum,long mountNum)[] arrayImages=new[] { ("photo",_imagesDb.Photo.DocNum,0L),("signed",_imagesDb.Signed.DocNum,0L),("old",_imagesDb.Old.DocNum,0L),("small",_imagesDb.Small.DocNum,0L),
				("original",_imagesDb.Original.DocNum,0L),("mount",0L,_imagesDb.Mount.MountNum),("photo again",_imagesDb.Photo.DocNum,0L) };
			List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
			List<Bitmap>[] arrayBitmaps=new[] { new List<Bitmap>(),new List<Bitmap>() };
			foreach(bool isApi in new[] { false,true }) {
				List<string> listMessages=WindowRig.Run(() => {
					using ModuleRig moduleRig=new ModuleRig(this,isApi);
					moduleRig.Show(_imagesDb.Anna);
					arrayTexts[isApi ? 1 : 0].Add(moduleRig.GetText());
					foreach((string name,long docNum,long mountNum) in arrayImages) {
						moduleRig.Select(docNum,mountNum);
						if(name=="signed") {
							ReadingRig.WaitUntil(() => moduleRig.GetText().Contains("(invalid signature)",StringComparison.Ordinal),"the signature is checked");
						}
						arrayTexts[isApi ? 1 : 0].Add(moduleRig.GetText());
						arrayBitmaps[isApi ? 1 : 0].Add(moduleRig.Draw());
					}
					moduleRig.Show(_imagesDb.Ben);
					arrayTexts[isApi ? 1 : 0].Add(moduleRig.GetText());
				});
				Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			}
			Assert.AreEqual(string.Join("\n\n",arrayTexts[0]),string.Join("\n\n",arrayTexts[1]));
			for(int i=0;i<arrayImages.Length;i++) {
				Assert.AreEqual("",Compare(arrayBitmaps[0][i],arrayBitmaps[1][i]),arrayImages[i].name);
				Assert.IsTrue(CountColors(arrayBitmaps[1][i])>3,"Something is drawn: "+arrayImages[i].name);
			}
			foreach(string text in new[] { "Old pictures (hidden)","Sample photo","Two bitewings","Its file is gone","Sample note","A text file" }) {
				StringAssert.Contains(string.Join("\n",arrayTexts[1]),text);
			}
			Assert.IsFalse(arrayTexts[1][0].Contains("Bitewing\n",StringComparison.Ordinal),"What lies in a mount is not in the list.");
			arrayBitmaps.SelectMany(x => x).ToList().ForEach(x => x.Dispose());
		}

		///<summary>Also what the module does not show itself: the windows it opens get these rows.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void EveryRow_IsTheSame_ColumnByColumn() {
			using ReadingRig readingRig=new ReadingRig(this,isApi:true);
			DataTable tableApi=ImageRowsOf(_imagesDb.Anna.PatNum);
			DataTable tableDb=Documents.GetTreeListTableForPatient(_imagesDb.Anna.PatNum,Prefs.GetBoolNoCache(PrefName.ImagingOrderDescending));
			Assert.IsTrue(tableDb.Rows.Count>5);
			string[] arrayColumns=tableDb.Columns.Cast<DataColumn>().Select(x => x.ColumnName).ToArray();
			string ToText(DataTable table) => string.Join("\n",table.Rows.Cast<DataRow>().Select(x => string.Join(" | ",arrayColumns.Select(y => x[y].ToString()))));
			Assert.AreEqual(ToText(tableDb),ToText(tableApi));
			ImageViewData imageViewData=ImageViewReads.Get(_imagesDb.Photo.DocNum,0,_imagesDb.Anna.PatNum)!;
			AssertSame(OpenPmsDentalBusiness.Crud.DocumentCrud.SelectOne(_imagesDb.Photo.DocNum),imageViewData.Document!);
			AssertSame(OpenPmsDentalBusiness.Crud.DocumentCrud.SelectOne(_imagesDb.Signed.DocNum),Documents.GetByNum(_imagesDb.Signed.DocNum));
			Assert.IsNull(Documents.GetByNum(999999,doReturnNullIfNotFound:true));
			Assert.AreEqual(0,Documents.GetByNum(999999).DocNum);
			AssertSame(OpenPmsDentalBusiness.Crud.DocumentCrud.SelectOne(_imagesDb.Signed.DocNum),ImageRecords.GetDocument(_imagesDb.Signed.DocNum,_imagesDb.Anna.PatNum)!);
			AssertSame(DocumentAdjusts.GetForDoc(_imagesDb.Photo.DocNum),imageViewData.GetAdjust(_imagesDb.Photo.DocNum)!);
			AssertSameRows(DrawingsOfDb.RefreshForDoc(_imagesDb.Photo.DocNum),imageViewData.ListImageDraws);
			Assert.IsNull(imageViewData.Place);
			ImageViewData imageViewDataMount=ImageViewReads.Get(0,_imagesDb.Mount.MountNum,_imagesDb.Anna.PatNum)!;
			AssertSame(Mounts.GetByNum(_imagesDb.Mount.MountNum),imageViewDataMount.Mount!);
			List<MountItem> listMountItems=MountItems.GetItemsForMount(_imagesDb.Mount.MountNum);
			AssertSameRows(listMountItems,imageViewDataMount.ListMountItems);
			AssertSameRows(Documents.GetDocumentsForMountItems(listMountItems).Where(x => x!=null).ToList(),imageViewDataMount.GetDocumentsOfItems(imageViewDataMount.ListMountItems).Where(x => x!=null).Select(x => x!).ToList());
			AssertSameRows(MountItemGuides.GetForMountItems(listMountItems.Select(x => x.MountItemNum).ToList()),imageViewDataMount.ListGuides);
			AssertSameRows(DrawingsOfDb.RefreshForMount(_imagesDb.Mount.MountNum),imageViewDataMount.ListImageDraws);
			PearlRequest pearlRequest=ImageViewReads.Get(_imagesDb.Small.DocNum,0,_imagesDb.Anna.PatNum)!.GetAnalysis(_imagesDb.Small.DocNum)!;
			PearlRequest pearlRequestDb=OpenPmsDentalBusiness.Crud.PearlRequestCrud.SelectOne("SELECT * FROM pearlrequest WHERE DocNum="+POut.Long(_imagesDb.Small.DocNum));
			Assert.AreEqual((pearlRequestDb.RequestStatus,pearlRequestDb.DateTSent,pearlRequestDb.DateTChecked),(pearlRequest.RequestStatus,pearlRequest.DateTSent,pearlRequest.DateTChecked));
			Assert.IsNull(ImageRecords.GetDocument(999999,_imagesDb.Anna.PatNum));
			Assert.IsNull(ImageRecords.GetMount(999999,_imagesDb.Anna.PatNum));
		}

		private static DataTable ImageRowsOf(long patNum) {
			ImagesModuleQuestion imagesModuleQuestion=new ImagesModuleQuestion(patNum);
			return new ImagesModuleData(imagesModuleQuestion,OpenPmsDentalBusiness.Api.SetupLists.SetupListCalls.Send<System.Text.Json.Nodes.JsonObject>(imagesModuleQuestion.MakeCall()).Value!).TableImages;
		}

		private static void AssertSameRows<T>(IReadOnlyList<T> rowsDb,IReadOnlyList<T> rowsApi) where T:TableBase {
			Assert.IsTrue(rowsDb.Count>0,typeof(T).Name);
			Assert.AreEqual(rowsDb.Count,rowsApi.Count,typeof(T).Name);
			for(int i=0;i<rowsDb.Count;i++) {
				AssertSame(rowsDb[i],rowsApi[i]);
			}
		}

		private static void AssertSame<T>(T rowDb,T rowApi) where T:TableBase {
			string[] arrayNotShown=new[] { nameof(Document.RawBase64),nameof(Document.Thumbnail),nameof(Document.OcrResponseData),nameof(TableBase.IsNew) };
			foreach(FieldInfo fieldInfo in typeof(T).GetFields(BindingFlags.Instance|BindingFlags.Public).Where(x => !arrayNotShown.Contains(x.Name))) {
				object? Get(T row) => fieldInfo.GetValue(row) is Color color ? color.ToArgb() : fieldInfo.GetValue(row)??"";
				Assert.AreEqual(Get(rowDb),Get(rowApi),typeof(T).Name+"."+fieldInfo.Name);
			}
		}

		[TestMethod]
		[Timeout(240000)]
		public void ThroughTheApi_ThePatientAndTheImages_CostTheWindowNoQuestionToTheDatabase() {
			List<string> GetCommands(bool isApi) {
				List<string> listCommands=new List<string>();
				WindowRig.Run(() => {
					using ModuleRig moduleRig=new ModuleRig(this,isApi);
					moduleRig.Show(_imagesDb.Ben);//what is read once per start is read
					moduleRig.Select(_imagesDb.OfBen.DocNum);
					moduleRig.Show(_imagesDb.Anna);
					moduleRig.Select(0,_imagesDb.Mount.MountNum);
					moduleRig.Show(_imagesDb.Ben);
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
						moduleRig.Show(_imagesDb.Anna);
						foreach(long docNum in new[] { _imagesDb.Photo.DocNum,_imagesDb.Signed.DocNum,_imagesDb.Small.DocNum }) {
							moduleRig.Select(docNum);
						}
						moduleRig.Select(0,_imagesDb.Mount.MountNum);
					}
					finally {
						QueryMonitor.Monitor=null;//this thread's own
					}
				});
				return listCommands;
			}
			Assert.IsTrue(GetCommands(isApi:false).Count>20,"The monitor sees today's questions.");
			List<string> listCommandsApi=GetCommands(isApi:true);
			Assert.AreEqual(0,listCommandsApi.Count,string.Join("\n",listCommandsApi));
		}
		#endregion Both ways

		#region Asking and showing
		///<summary>The opening of the patient is the one that is logged; the image is a second question, and the file the third. What is shown costs nothing again.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void EachThing_IsAskedForOnce() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(this,isApi:true);
				moduleRig.Show(_imagesDb.Anna);
				string list="GET /imagesmodules/"+_imagesDb.Anna.PatNum;
				ModuleRig.WaitUntil(() => moduleRig.Kit!.Server.GetRequests().Any(x => x.PathAndQuery.EndsWith("/documents/Adopt",StringComparison.Ordinal)),"the files of the patient's folder");//behind the screen
				List<string> listCalls=moduleRig.TakeCalls();
				Assert.AreEqual(1,listCalls.Count(x => x.StartsWith(list,StringComparison.Ordinal) && !x.EndsWith("(again)",StringComparison.Ordinal)),string.Join("\n",listCalls));
				moduleRig.Select(_imagesDb.Photo.DocNum);
				string document="/documents/"+_imagesDb.Photo.DocNum;
				Assert.AreEqual("GET "+document+"/View\nGET "+document+"/File",string.Join("\n",moduleRig.TakeCalls()));
				moduleRig.Select(_imagesDb.Photo.DocNum);
				moduleRig.Show(_imagesDb.Anna);
				Assert.AreEqual("",string.Join("\n",moduleRig.TakeCalls()),"Nothing changed.");
				Assert.IsTrue(moduleRig.Display!.IsDocumentShowing(),"The image stays.");
				moduleRig.Select(0,_imagesDb.Mount.MountNum);
				string[] arrayExpected=new[] { "GET /mounts/"+_imagesDb.Mount.MountNum+"/View","GET /documents/"+_imagesDb.Working.DocNum+"/File","GET /documents/"+_imagesDb.Second.DocNum+"/File",
					"GET /documents/"+_imagesDb.Unmounted.DocNum+"/File" };
				Assert.AreEqual(string.Join("\n",arrayExpected.OrderBy(x => x,StringComparer.Ordinal)),string.Join("\n",moduleRig.TakeCalls().OrderBy(x => x,StringComparer.Ordinal)));
				moduleRig.Module.ModuleUnselected();
				Assert.IsNull(moduleRig.Patient_);
				Assert.IsFalse(moduleRig.IsListed(_imagesDb.Photo.DocNum));
				moduleRig.Show(_imagesDb.Anna);
				Assert.IsTrue(moduleRig.TakeCalls().Any(x => x.StartsWith(list,StringComparison.Ordinal) && !x.EndsWith("(again)",StringComparison.Ordinal)),"Opened again.");
			});
		}

		///<summary>READS-HELD: the click that chose the patient, or a key right after it, can still end on what is drawn of the one before.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACommandWhileAPatientIsOnTheWay_DoesNothing() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(this,isApi:true,isHosted:true);
				moduleRig.Show(_imagesDb.Ben);
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				moduleRig.Practice!.HoldReads=holdReads;
				moduleRig.Module.ModuleSelected(_imagesDb.Anna.PatNum);
				Assert.IsTrue(moduleRig.Module.IsHoldingCommands);
				moduleRig.TakeCalls();
				HeldCommandsTests.Press(moduleRig.Module);
				WindowRig.CallThis(moduleRig.Module,"ToolBarCamera_Click",moduleRig.Module,EventArgs.Empty);
				ReadingRig.Pump(300);
				Assert.IsTrue(moduleRig.Module.IsHoldingCommands,"Nobody is shown yet, and nobody else was chosen.");
				Assert.AreEqual("",string.Join(", ",moduleRig.TakeCalls().Where(x => !x.Contains(_imagesDb.Anna.PatNum.ToString(),StringComparison.Ordinal))));
				holdReads.Set();
				moduleRig.WaitShown();
				Assert.IsFalse(moduleRig.Module.IsHoldingCommands);
				Assert.AreEqual(_imagesDb.Anna.PatNum,moduleRig.Patient_!.PatNum);
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
		}

		[TestMethod]
		[Timeout(180000)]
		public void WhileAnAnswerIsOnTheWay_NothingOfTheOneBeforeWorks_AndWithoutOneItSaysSo() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(this,isApi:true,isHosted:true);
				moduleRig.Show(_imagesDb.Ben);
				moduleRig.Select(_imagesDb.OfBen.DocNum);
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				moduleRig.Practice!.HoldReads=holdReads;
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				moduleRig.Module.ModuleSelected(_imagesDb.Anna.PatNum);
				Assert.IsTrue(stopwatch.ElapsedMilliseconds<5000,"It does not wait: "+stopwatch.ElapsedMilliseconds);
				Assert.IsNull(moduleRig.Patient_);
				Assert.IsFalse(moduleRig.Display?.IsDocumentShowing()==true);
				Assert.AreEqual(moduleRig.Module.ClientRectangle,moduleRig.Notice!.Bounds,"Every click ends on it.");
				ReadingRig.Pump(700);
				Assert.AreEqual("Loading...",moduleRig.Notice.Text);
				Assert.IsFalse(moduleRig.IsListed(_imagesDb.OfBen.DocNum));
				holdReads.Set();
				moduleRig.Practice.HoldReads=null;
				moduleRig.WaitShown();
				Assert.IsFalse(moduleRig.Notice.Visible);
				Assert.IsTrue(moduleRig.IsListed(_imagesDb.Photo.DocNum));
				//The image
				moduleRig.Practice.IsDown=true;
				moduleRig.Module.SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,_imagesDb.Photo.DocNum));
				ReadingRig.WaitUntil(() => moduleRig.NoticeOfImage?.Text.StartsWith("The image cannot be shown now.",StringComparison.Ordinal)==true,"the reason");
				Assert.IsTrue(moduleRig.IsListed(_imagesDb.Photo.DocNum),"The list stays.");
				Assert.AreEqual(moduleRig.Display!.ClientRectangle,moduleRig.NoticeOfImage!.Bounds);
				moduleRig.Window.Width-=100;
				Assert.AreEqual(moduleRig.Display!.ClientRectangle,moduleRig.NoticeOfImage!.Bounds,"Also in another size.");
				moduleRig.Practice.IsDown=false;
				ReadingRig.WaitUntil(() => moduleRig.Display!.IsDocumentShowing(),"the image, by itself");
				//The patient
				moduleRig.Practice.IsDown=true;
				moduleRig.Module.ModuleSelected(_imagesDb.Ben.PatNum);
				ReadingRig.WaitUntil(() => moduleRig.Notice.Text.StartsWith("The images cannot be shown now.",StringComparison.Ordinal),"the reason");
				Assert.IsFalse(moduleRig.IsListed(_imagesDb.Photo.DocNum));
				Assert.AreEqual(moduleRig.Module.Width,moduleRig.Notice.Width);
				Assert.AreEqual(moduleRig.Module.Height,moduleRig.Notice.Bottom);
				moduleRig.Practice.IsDown=false;
				moduleRig.WaitShown();
				Assert.IsTrue(moduleRig.IsListed(_imagesDb.OfBen.DocNum));
			});
		}

		///<summary>Paste is always there: right after a click on an image it asked for the category of one that the display did not know yet, and the copy went into the default category.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhatIsPastedBeforeTheChosenImageIsHere_GoesIntoItsCategory() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(this,isApi:true,isHosted:true);
				moduleRig.Show(_imagesDb.Anna);
				Assert.AreNotEqual(_imagesDb.DefXrays.DefNum,Defs.GetImageCategoryForNew(0),"Not the default one.");
				long GetCategory() => (long)typeof(ControlImageDisplay).GetMethod("GetCurrentCategory",FLAGS)!.Invoke(moduleRig.Display,null)!;
				foreach((EnumImageNodeType enumImageNodeType,long key,long defNumExpected) in new[] { (EnumImageNodeType.Document,_imagesDb.Small.DocNum,_imagesDb.DefXrays.DefNum),
					(EnumImageNodeType.Mount,_imagesDb.Mount.MountNum,_imagesDb.DefXrays.DefNum),(EnumImageNodeType.Document,_imagesDb.Old.DocNum,Defs.GetImageCategoryForNew(0)) })//hidden: nothing new goes there
				{
					using ManualResetEventSlim holdReads=new ManualResetEventSlim();
					moduleRig.Practice!.HoldReads=holdReads;
					moduleRig.Module.SelectTreeNode1(new NodeTypeAndKey(enumImageNodeType,key));
					Assert.IsNull(moduleRig.Display!.ViewShown,"It is on its way.");
					Assert.AreEqual(defNumExpected,GetCategory(),enumImageNodeType+" "+key);
					holdReads.Set();
					moduleRig.Practice.HoldReads=null;
					moduleRig.WaitShown();
					Assert.AreEqual(defNumExpected,GetCategory(),enumImageNodeType+" "+key+", shown");
				}
			});
		}

		///<summary>A mount, its places and its images by their numbers alone, as a camera session, a capture and other areas ask for them, and the whole picture as a sheet has it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AMountByItsNumber_IsTheSame_BothWays() {
			string[] arrayTexts=new string[2];
			for(int i=0;i<2;i++) {
				using ReadingRig readingRig=new ReadingRig(this,isApi:i==1);
				List<MountItem> listMountItems=MountItems.GetItemsForMount(_imagesDb.Mount.MountNum);
				ImagingCapture.Photo.PhotoMountState photoMountState=new ImagingCapture.Photo.OdPhotoStore().GetMountState(_imagesDb.Mount.MountNum);
				using Bitmap bitmap=OpenPmsDentalBusiness.MountHelper.GetBitmapOfMountFromDb(_imagesDb.Mount.MountNum);
				arrayTexts[i]=Mounts.GetByNum(_imagesDb.Mount.MountNum).Description+"\n"+string.Join("\n",listMountItems.Select(x => x.MountItemNum+" "+x.ItemOrder+" "+x.TextShowing))+"\n"
					+string.Join(",",Documents.GetDocumentsForMountItems(listMountItems).Select(x => x?.DocNum??0))+"\n"+string.Join("\n",photoMountState.ListSlots.Select(x => x.MountItemNum+" "+x.GuideLabel))
					+"\n"+bitmap.Width+"x"+bitmap.Height;
				Assert.AreEqual(0L,Mounts.GetByNum(-5).MountNum);
				Assert.AreEqual(0,MountItems.GetItemsForMount(-5).Count);
				Assert.IsNull(OpenPmsDentalBusiness.MountHelper.GetBitmapOfMountFromDb(-5));
				Assert.IsNull(new ImagingCapture.Photo.OdPhotoStore().GetMountState(-5));
			}
			Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
			StringAssert.StartsWith(arrayTexts[1],"Two bitewings");
			StringAssert.Contains(arrayTexts[1],"Right side");
		}

		///<summary>Places all over the program take the patient's folder and join a document's name to it. With the images read and saved through the API there is no folder, and the path is that of a copy.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AFileByItsFolder_IsACopy_AndNoFolderIsLookedFor() {
			using ReadingRig readingRig=new ReadingRig(this,isApi:true);
			Func<ApiArea,bool>? funcOld=ApiRouting.FuncIsRoutedOverride;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Images;
			string path="";
			try {
				string patFolder=ImageStore.GetPatientFolder(new Patient { PatNum=_imagesDb.Ben.PatNum,ImageFolder="" },"");
				Assert.AreEqual("",patFolder);
				path=StoredFiles.TryGetPath(patFolder,_imagesDb.OfBen)!;
				CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(_folderTemp,"Images",_imagesDb.Ben.ImageFolder.Substring(0,1),_imagesDb.Ben.ImageFolder,_imagesDb.OfBen.FileName)),File.ReadAllBytes(path));
				Assert.IsFalse(path.StartsWith(_folderTemp,StringComparison.OrdinalIgnoreCase),path);
				Assert.IsFalse(File.Exists(StoredFiles.GetPath(patFolder,_imagesDb.Missing)),"Its file is gone.");
				Assert.IsNull(StoredFiles.TryGetPath(patFolder,new Document()));
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=funcOld;
				File.Delete(path);
			}
		}

		///<summary>The patient's picture, as Family, the bubble of an appointment, the printed Chart and a capture session show it: the newest of the category for them. Without a folder of images through the API.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ThePatientsPicture_IsTheNewestOfItsCategory_BothWays() {
			ScratchDb.Connect(_dbName);
			DataCore.NonQ("UPDATE definition SET ItemOrder=-1 WHERE DefNum="+_imagesDb.DefPhotos.DefNum);//the first category for them counts
			try {
				long[] arrayDocNums=new long[2];
				for(int i=0;i<2;i++) {
					using ReadingRig readingRig=new ReadingRig(this,isApi:i==1);
					Cache.Refresh(InvalidType.Defs);
					Document document=Documents.GetPatPictFromDb(_imagesDb.Ben.PatNum);
					arrayDocNums[i]=document.DocNum;
					Assert.AreEqual((_imagesDb.Ben.PatNum,_imagesDb.OfBen.FileName),(document.PatNum,document.FileName));
					Assert.IsNull(Documents.GetPatPictFromDb(-5));
					if(i==0) {
						continue;
					}
					using Bitmap bitmap=Documents.GetPatPict(_imagesDb.Ben.PatNum,"");
					Assert.AreEqual((100,Color.Teal.ToArgb()),(bitmap.Width,bitmap.GetPixel(50,20).ToArgb()),"The small picture of the service.");
					readingRig.Practice!.IsDown=true;
					Assert.IsNull(Documents.GetPatPict(_imagesDb.Ben.PatNum,""),"Without an answer there is none, and nothing stops.");
				}
				Assert.AreEqual(arrayDocNums[0],arrayDocNums[1]);
				Assert.AreEqual(_imagesDb.OfBen.DocNum,arrayDocNums[1]);
			}
			finally {
				DataCore.NonQ("UPDATE definition SET ItemOrder=500 WHERE DefNum="+_imagesDb.DefPhotos.DefNum);
				Cache.Refresh(InvalidType.Defs);
			}
		}

		[TestMethod]
		[Timeout(180000)]
		public void WhatTheServiceSays_ComesAfterASentenceOfTheProgram() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(this,isApi:true);
				moduleRig.Show(_imagesDb.Anna);
				moduleRig.Practice!.IsDown=true;
				string refusal=(string)typeof(ControlImages).GetMethod("GetGroupRefusal",FLAGS)!.Invoke(moduleRig.Module,new object[] { new List<long> { _imagesDb.Photo.DocNum } })!;
				Assert.AreEqual("The images cannot be regrouped now.\r\nThe database cannot be reached",refusal);
			});
			ApiException apiException=new ApiException("deleteDocuments",409,"conflict","","It changed.");
			Assert.AreEqual("The image was not deleted.\r\nIt changed.",ControlImageDisplay.GetTextAfter("The image was not deleted.",apiException));
			Assert.AreEqual("The file is open.",ControlImageDisplay.GetTextAfter("The image was not deleted.",new IOException("The file is open.")),"as it always was");
		}

		[TestMethod]
		public void AFileThatIsMissing_OrCannotBeGivenNow_IsToldApart() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(this,isApi:true);
				moduleRig.Show(_imagesDb.Anna);
				moduleRig.Select(_imagesDb.Missing.DocNum);
				ReadingRig.Pump(300);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],_imagesDb.Missing.FileName);
			Assert.IsFalse(listMessages[0].Contains("\\",StringComparison.Ordinal),"No path: "+listMessages[0]);
			listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(this,isApi:true);
				moduleRig.Show(_imagesDb.Anna);
				moduleRig.Practice!.CodeFile="store_unavailable";
				moduleRig.Practice.StatusFile=503;
				moduleRig.Select(_imagesDb.Photo.DocNum);
				ReadingRig.Pump(300);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"cannot be shown now");
		}

		[TestMethod]
		[Timeout(180000)]
		public void ADeletedImage_IsSaidOnce_AndAPatientThatIsGone_LeavesNobody() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(this,isApi:true);
				moduleRig.Show(_imagesDb.Anna);
				DataCore.NonQ("DELETE FROM document WHERE DocNum="+_imagesDb.Old.DocNum);
				moduleRig.Practice!.Change();
				moduleRig.Module.SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,_imagesDb.Old.DocNum));
				ReadingRig.WaitUntil(() => !moduleRig.IsListed(_imagesDb.Old.DocNum),"the list without it");
				Assert.IsFalse(moduleRig.Display?.IsDocumentShowing()==true);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"Document was previously deleted.");
			listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(this,isApi:true);
				moduleRig.Module.ModuleSelected(999999);
				ReadingRig.WaitUntil(() => moduleRig.Notice?.Visible==false && moduleRig.Screen!.Question==null,"nobody");
				Assert.IsNull(moduleRig.Patient_);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"has been deleted by another workstation");
		}
		#endregion Asking and showing

		#region What changes meanwhile
		///<summary>On another computer: the list and the image follow by themselves, and what is chosen stays chosen.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhatAnotherComputerChanges_ShowsByItself() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(this,isApi:true);
				moduleRig.Show(_imagesDb.Anna);
				moduleRig.Select(_imagesDb.Photo.DocNum);
				long patNum=_imagesDb.Anna.PatNum;
				moduleRig.Happens("document.updated",patNum,"UPDATE document SET Description='Another name',DegreesRotated=0 WHERE DocNum="+_imagesDb.Photo.DocNum);
				ReadingRig.WaitUntil(() => moduleRig.GetText().Contains("Another name",StringComparison.Ordinal),"the new name in the list");
				ReadingRig.WaitUntil(() => moduleRig.Display!.GetDocumentShowing(0).DegreesRotated==0,"the image as it is now");
				Assert.AreEqual(_imagesDb.Photo.DocNum,moduleRig.Selector.GetSelectedKey());
				moduleRig.WaitShown();
				moduleRig.Happens("imagedraw.created",patNum,"DELETE FROM imagedraw WHERE DocNum="+_imagesDb.Photo.DocNum);
				ReadingRig.WaitUntil(() => ((List<ImageDraw>)typeof(ControlImageDisplay).GetField("_listImageDraws",FLAGS)!.GetValue(moduleRig.Display)!).Count==0,"the drawings are gone");
				//The image that is shown is deleted: it says so in its place, and no window is in the way.
				moduleRig.Happens("document.deleted",patNum,"DELETE FROM document WHERE DocNum="+_imagesDb.Photo.DocNum);
				ReadingRig.WaitUntil(() => !moduleRig.IsListed(_imagesDb.Photo.DocNum),"the list without it");
				ReadingRig.WaitUntil(() => !moduleRig.Display!.IsDocumentShowing(),"the image is gone");
			});
			Assert.IsTrue(listMessages.Count<=1,string.Join(" | ",listMessages));
		}

		///<summary>api-reads.md, section 6: the X-ray on the screen stays while the API is away, also after Refresh, and what changed meanwhile comes by itself.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhileTheApiIsAway_TheImageOnTheScreenStays() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(this,isApi:true);
				moduleRig.Show(_imagesDb.Anna);
				moduleRig.Select(_imagesDb.Photo.DocNum);
				using Bitmap bitmapBefore=moduleRig.Draw();
				moduleRig.Practice!.IsDown=true;
				moduleRig.Happens("document.updated",_imagesDb.Anna.PatNum,"UPDATE document SET Description='Changed meanwhile' WHERE DocNum="+_imagesDb.Photo.DocNum);
				moduleRig.Module.RefreshImagesAnew();
				ReadingRig.WaitUntil(() => moduleRig.Module.ShownAsOf?.IsUnanswered==true,"asked in vain for a while");
				Assert.IsTrue(moduleRig.Display!.IsDocumentShowing());
				Assert.IsTrue(moduleRig.IsListed(_imagesDb.Photo.DocNum));
				Assert.IsFalse(moduleRig.Notice!.Visible);
				Assert.IsFalse(moduleRig.NoticeOfImage!.Visible);
				using(Bitmap bitmapAway=moduleRig.Draw()) {
					Assert.AreEqual("",Compare(bitmapBefore,bitmapAway));
				}
				moduleRig.Practice.IsDown=false;
				ReadingRig.WaitUntil(() => moduleRig.GetText().Contains("Changed meanwhile",StringComparison.Ordinal),"the change, by itself");
				Assert.IsFalse(moduleRig.Module.ShownAsOf!.Value.IsUnanswered);
				Assert.IsTrue(moduleRig.Display!.IsDocumentShowing());
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>What is saved here: the save names the list that is shown, and its answer comes with it. The image is asked for once, and its file not again.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ASave_BringsWhatItChanged() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(this,isApi:true);
				moduleRig.Practice!.ActionSave=(document,jsonObject) => DataCore.NonQ("UPDATE document SET DocCategory="+(long)jsonObject["DocCategory"]!+" WHERE DocNum="+document.DocNum);
				moduleRig.Show(_imagesDb.Anna);
				moduleRig.Select(_imagesDb.Photo.DocNum);
				moduleRig.TakeCalls();
				typeof(ControlImages).GetMethod("imageSelector_DraggedToCategory",FLAGS)!.Invoke(moduleRig.Module,new object?[] { null,new DragEventArgsOD { DocNum=_imagesDb.Photo.DocNum,DefNumNew=_imagesDb.DefXrays.DefNum } });
				ReadingRig.WaitUntil(() => moduleRig.GetText().Contains("Document "+_imagesDb.Photo.DocNum+" 0 "+_imagesDb.DefXrays.DefNum+" ",StringComparison.Ordinal),"the image under its new category");
				moduleRig.WaitShown();
				RecordedRequest recordedRequest=moduleRig.Kit!.Server.GetRequests().Single(x => x.Method=="PUT" && !x.PathAndQuery.Contains("Thumbnail",StringComparison.Ordinal));
				StringAssert.Contains(recordedRequest.GetHeader("Openpms-Screen"),"getImagesModule");
				string document="GET /documents/"+_imagesDb.Photo.DocNum;//the save's own reading of what it changes
				List<string> listCalls=moduleRig.TakeCalls().Where(x => x.StartsWith("GET",StringComparison.Ordinal) && x!=document).ToList();
				Assert.IsTrue(listCalls.Count<=1 && listCalls.All(x => x.StartsWith(document+"/View",StringComparison.Ordinal)),"The list came with the save: "+string.Join("\n",listCalls));
				Assert.AreEqual(_imagesDb.DefXrays.DefNum,moduleRig.Display!.GetDocumentShowing(0).DocCategory);
			});
		}
		#endregion What changes meanwhile

		#region The windows
		///<summary>The other image of the pair in the same words, a file name and no path.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ImageInfo_SaysTheSameOfThePair_AndNoPathOfTheServer() {
			List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
			foreach(bool isApi in new[] { false,true }) {
				WindowRig.Run(() => {
					using ReadingRig readingRig=new ReadingRig(this,isApi);
					foreach(Document document in new[] { _imagesDb.Working,_imagesDb.Original,_imagesDb.Photo }) {
						FrmDocInfo frmDocInfo=new FrmDocInfo(_imagesDb.Anna,document) { ActionOpenDocument=_ => { } };
						frmDocInfo.FrmDocInfo_Load(frmDocInfo,EventArgs.Empty);
						WpfControls.UI.Label labelPair=(WpfControls.UI.Label)frmDocInfo.FindName("labelPair");
						if(isApi && document!=_imagesDb.Photo) {
							ReadingRig.WaitUntil(() => labelPair.Visible,"the pair");
						}
						ReadingRig.Pump(200);
						arrayTexts[isApi ? 1 : 0].Add((labelPair.Visible ? labelPair.Text+" / "+labelPair.ToolTip : "no pair")+" / "+((WpfControls.UI.Button)frmDocInfo.FindName("butPairOpen")).Visible);
						if(isApi) {
							Assert.AreEqual(document.FileName,((WpfControls.UI.TextBox)frmDocInfo.FindName("textFileName")).Text);
						}
					}
				});
			}
			Assert.AreEqual(string.Join("\n",arrayTexts[0]),string.Join("\n",arrayTexts[1]));
			StringAssert.Contains(arrayTexts[1][0],"16-bit original: Sample X-rays");
			StringAssert.Contains(arrayTexts[1][1],"Display image in \"Two bitewings\", slot 1");
			StringAssert.Contains(arrayTexts[1][2],"no pair");
		}

		///<summary>The list and the picture are the same, and each question says what the image is for.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ThePicker_ShowsTheSame_AndSaysWhatItIsFor() {
			List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
			List<Bitmap>[] arrayBitmaps=new[] { new List<Bitmap>(),new List<Bitmap>() };
			foreach(bool isApi in new[] { false,true }) {
				List<string> listMessages=WindowRig.Run(() => {
					using ReadingRig readingRig=new ReadingRig(this,isApi);
					foreach((long docNum,long mountNum) in new[] { (_imagesDb.Photo.DocNum,0L),(0L,_imagesDb.Mount.MountNum) }) {
						using FormImagePickerPatient formImagePickerPatient=new FormImagePickerPatient { PatientCur=_imagesDb.Anna,DocNumSelected=docNum,MountNumSelected=mountNum,
							Access=new ImageAccess(ImageChosenFor.Sheet,_imagesDb.Anna.PatNum,55),StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0) };
						formImagePickerPatient.Show();
						PictureBox pictureBox=(PictureBox)typeof(FormImagePickerPatient).GetField("pictureBox",FLAGS)!.GetValue(formImagePickerPatient)!;
						ReadingRig.WaitUntil(() => pictureBox.Image!=null,"the picture");
						ReadingRig.Pump(200);
						ImageSelector imageSelector=(ImageSelector)typeof(FormImagePickerPatient).GetField("imageSelector",FLAGS)!.GetValue(formImagePickerPatient)!;
						arrayTexts[isApi ? 1 : 0].Add(string.Join("\n",((IEnumerable)typeof(ImageSelector).GetField("_listNodeObjTags",FLAGS)!.GetValue(imageSelector)!).Cast<object>()
							.Select(x => x.GetType().GetField("DocNum")!.GetValue(x)+" "+x.GetType().GetField("Description")!.GetValue(x)))+"\n"+imageSelector.GetSelectedKey());
						arrayBitmaps[isApi ? 1 : 0].Add(new Bitmap(pictureBox.Image!));
						formImagePickerPatient.Close();
					}
					if(isApi) {
						List<string> listCalls=readingRig.TakeCalls(isWithSmall:true).Where(x => x.StartsWith("GET",StringComparison.Ordinal)).ToList();
						Assert.IsTrue(listCalls.Count>5);
						Assert.AreEqual("",string.Join("\n",listCalls.Where(x => !x.Contains("For=Sheet",StringComparison.Ordinal) || !x.Contains("SheetNum=55",StringComparison.Ordinal))));
						Assert.IsFalse(listCalls.Any(x => x.Contains("imagesmodules",StringComparison.Ordinal)));
					}
				});
				Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			}
			for(int i=0;i<2;i++) {
				Assert.AreEqual(arrayTexts[0][i],arrayTexts[1][i]);
				Assert.AreEqual("",Compare(arrayBitmaps[0][i],arrayBitmaps[1][i]),"Picture "+i);
			}
			arrayBitmaps.SelectMany(x => x).ToList().ForEach(x => x.Dispose());
		}

		[TestMethod]
		[Timeout(180000)]
		public void ThePicker_WithoutAnAnswer_SaysSo_AndTellsWhatIsGone() {
			List<string> listMessages=WindowRig.Run(() => {
				using ReadingRig readingRig=new ReadingRig(this,isApi:true);
				FormImagePickerPatient Open() {
					FormImagePickerPatient formImagePickerPatient=new FormImagePickerPatient { PatientCur=_imagesDb.Anna,Access=new ImageAccess(ImageChosenFor.Email,_imagesDb.Anna.PatNum),
						StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0) };
					formImagePickerPatient.Show();
					return formImagePickerPatient;
				}
				ScreenNoticePanel NoticeOf(FormImagePickerPatient formImagePickerPatient) => (ScreenNoticePanel)typeof(FormImagePickerPatient).GetField("_screenNoticePanel",FLAGS)!.GetValue(formImagePickerPatient)!;
				readingRig.Practice!.IsDown=true;
				using(FormImagePickerPatient formImagePickerPatient=Open()) {
					ReadingRig.WaitUntil(() => NoticeOf(formImagePickerPatient).Text.StartsWith("The images cannot be shown now.",StringComparison.Ordinal),"the reason");
				}
				readingRig.Practice.IsDown=false;
				using(FormImagePickerPatient formImagePickerPatient=Open()) {
					ImageSelector imageSelector=(ImageSelector)typeof(FormImagePickerPatient).GetField("imageSelector",FLAGS)!.GetValue(formImagePickerPatient)!;
					ReadingRig.WaitUntil(() => imageSelector.GetRow(EnumImageNodeType.Document,_imagesDb.Old.DocNum)!=null,"the list");
					void Choose(long docNum) {
						imageSelector.SetSelected(EnumImageNodeType.Document,docNum);
						typeof(FormImagePickerPatient).GetMethod("imageSelector_SelectionChangeCommitted",FLAGS)!.Invoke(formImagePickerPatient,new object?[] { null,EventArgs.Empty });
					}
					readingRig.Practice.StatusFile=503;
					Choose(_imagesDb.Photo.DocNum);
					ReadingRig.WaitUntil(() => NoticeOf(formImagePickerPatient).Text.StartsWith("This image cannot be shown now.",StringComparison.Ordinal),"the reason");
					Assert.IsNotNull(imageSelector.GetRow(EnumImageNodeType.Document,_imagesDb.Old.DocNum),"The list stays.");
					readingRig.Practice.StatusFile=0;
					DataCore.NonQ("DELETE FROM document WHERE DocNum="+_imagesDb.Old.DocNum);
					Choose(_imagesDb.Old.DocNum);
					ReadingRig.WaitUntil(() => imageSelector.GetRow(EnumImageNodeType.Document,_imagesDb.Old.DocNum)==null,"the list without it");
					ReadingRig.Pump(200);
				}
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"Document was previously deleted.");
		}

		///<summary>Reconcile Medications: the list of the patient's documents, and the picture as it looks in Images, turned and cropped: it showed the file as it is.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ReconcileMedications_ShowsTheListOfDocuments_AndThePictureAsItLooksInImages() {
			List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
			foreach(bool isApi in new[] { false,true }) {
				WindowRig.Run(() => {
					using ReadingRig readingRig=new ReadingRig(this,isApi);
					using(FormImageSelect formImageSelect=new FormImageSelect { PatNum=_imagesDb.Anna.PatNum,StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0) }) {
						formImageSelect.Show();
						GridOD gridOD=(GridOD)typeof(FormImageSelect).GetField("gridMain",FLAGS)!.GetValue(formImageSelect)!;
						ReadingRig.WaitUntil(() => gridOD.ListGridRows.Count>0,"the documents");
						arrayTexts[isApi ? 1 : 0].Add(string.Join("\n",gridOD.ListGridRows.Select(x => string.Join(" | ",x.Cells.Select(y => y.Text))).OrderBy(x => x,StringComparer.Ordinal)));
						formImageSelect.Close();
					}
					using FormMedicationReconcile formMedicationReconcile=new FormMedicationReconcile { PatientCur=_imagesDb.Anna };
					if(isApi) {
						typeof(FormMedicationReconcile).GetMethod("ShowListImageRouted",FLAGS)!.Invoke(formMedicationReconcile,new object[] { _imagesDb.Photo.DocNum });
					}
					else {
						typeof(FormMedicationReconcile).GetMethod("ShowListImage",FLAGS)!.Invoke(formMedicationReconcile,new object[] { Documents.GetByNum(_imagesDb.Photo.DocNum) });
					}
					FieldInfo fieldInfo=typeof(FormMedicationReconcile).GetField("_bitmapOriginal",FLAGS)!;
					ReadingRig.WaitUntil(() => fieldInfo.GetValue(formMedicationReconcile)!=null,"the picture");
					Bitmap bitmap=(Bitmap)fieldInfo.GetValue(formMedicationReconcile)!;
					Assert.AreEqual(new Size(90,60),bitmap.Size,"The part of the file that Images shows; the file is 120 by 80.");
					arrayTexts[isApi ? 1 : 0].Add(string.Join(" ",Enumerable.Range(0,90*60).Select(x => bitmap.GetPixel(x%90,x/90).ToArgb().ToString("x"))));
					arrayTexts[isApi ? 1 : 0].Add(((Control)typeof(FormMedicationReconcile).GetField("textDocDateDesc",FLAGS)!.GetValue(formMedicationReconcile)!).Text);
				});
			}
			Assert.AreEqual(string.Join("\n",arrayTexts[0]),string.Join("\n",arrayTexts[1]));
			StringAssert.Contains(arrayTexts[1][0],"Bitewing","Also those in a mount.");
		}

		///<summary>What an e-mail gets: the file of a PDF or the picture, never a path.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void TheImageOfAFormAndOfATask_AreNamedByTheirDate_WithTheRightOfTheForm() {
			WindowRig.Run(() => {
				using ReadingRig readingRig=new ReadingRig(this,isApi:true);
				foreach((string fieldValue,string box,string expected) in new[] { (_imagesDb.Photo.DocNum.ToString(),"textFieldValueDoc","5/6/2026 Sample photo"),
					("MountNum:"+_imagesDb.Mount.MountNum,"textFieldValueMount","5/6/2026 Two bitewings"),("999999","textFieldValueDoc","Document was previously deleted.") })
				{
					using FormSheetFieldEditPatImage formSheetFieldEditPatImage=new FormSheetFieldEditPatImage { SheetCur=new Sheet { SheetNum=55,PatNum=_imagesDb.Anna.PatNum,Height=1000 },
						SheetFieldCur=new SheetField { FieldValue=fieldValue,FieldName="" },StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0) };
					formSheetFieldEditPatImage.Show();
					Control control=(Control)typeof(FormSheetFieldEditPatImage).GetField(box,FLAGS)!.GetValue(formSheetFieldEditPatImage)!;
					ReadingRig.WaitUntil(() => control.Text!="","the image's name");
					Assert.AreEqual(expected,control.Text);
					formSheetFieldEditPatImage.Close();
				}
				List<string> listCalls=readingRig.TakeCalls();
				Assert.IsTrue(listCalls.TrueForAll(x => x.Contains("For=Sheet",StringComparison.Ordinal) && x.Contains("SheetNum=55",StringComparison.Ordinal)),string.Join("\n",listCalls));
			});
		}
		#endregion The windows

		///<summary>The program's zoom enlarges the toolbar as a whole: its host's font, which the zoom enlarges as well, does not enlarge the words a second time.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void TheToolbarsWords_GrowWithTheZoom_Once() {
			int zoomOld=ComputerPrefs.LocalComputer.Zoom;
			Dictionary<int,double> dictSizes=new Dictionary<int,double>();
			try {
				foreach(int zoom in new[] { 100,150 }) {
					ComputerPrefs.LocalComputer.Zoom=zoom;
					WindowRig.Run(() => {
						using ModuleRig moduleRig=new ModuleRig(this,isApi:false,isHosted:true);
						moduleRig.Show(_imagesDb.Anna);
						WpfControls.UI.ToolBar toolBar=(WpfControls.UI.ToolBar)typeof(ControlImages).GetField("toolBarMain",FLAGS)!.GetValue(moduleRig.Module)!;
						System.Windows.Controls.Panel stackPanel=(System.Windows.Controls.Panel)typeof(WpfControls.UI.ToolBar).GetField("stackPanel",FLAGS)!.GetValue(toolBar)!;
						dictSizes[zoom]=stackPanel.Children.OfType<ToolBarButton>().First().FontSize*((System.Windows.Media.ScaleTransform)toolBar.LayoutTransform).ScaleY;
						if(zoom==100) {//as large as its host gave them before
							Control control=(Control)typeof(ControlImages).GetField("elementHostToolBarMain",FLAGS)!.GetValue(moduleRig.Module)!;
							Assert.AreEqual(control.Font.SizeInPoints*96/72,dictSizes[zoom],0.01);
						}
					});
				}
			}
			finally {
				ComputerPrefs.LocalComputer.Zoom=zoomOld;
			}
			Assert.AreEqual(1.5,dictSizes[150]/dictSizes[100],0.01);
		}

		#region Pictures
		[TestMethod]
		[Timeout(600000)]
		public void Gallery_WhileThereIsNoAnswer_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			Directory.CreateDirectory(folder);
			int zoomOld=ComputerPrefs.LocalComputer.Zoom;
			try {
				foreach(int zoom in new[] { 100,150 }) {
					ComputerPrefs.LocalComputer.Zoom=zoom;
					void Save(Form form,string name) {
						ReadingRig.Pump(300);
						using Bitmap bitmap=new Bitmap(form.Width,form.Height);
						using(Graphics g=Graphics.FromImage(bitmap)) {
							IntPtr hdc=g.GetHdc();
							PrintWindow(form.Handle,hdc,2);//PW_RENDERFULLCONTENT: DrawToBitmap paints what is in front first, and the rest over it
							g.ReleaseHdc(hdc);
						}
						bitmap.Save(Path.Combine(folder,name+"-"+zoom+".png"),System.Drawing.Imaging.ImageFormat.Png);
					}
					WindowRig.Run(() => {//as it is without the OpenPMS API: a shown mount looks the same
						using ModuleRig moduleRig=new ModuleRig(this,isApi:false,isHosted:true);
						moduleRig.Show(_imagesDb.Anna);
						moduleRig.Select(0,_imagesDb.Mount.MountNum);
						Save(moduleRig.Window,"0-before-images-a-mount");
					});
					WindowRig.Run(() => {
						using ModuleRig moduleRig=new ModuleRig(this,isApi:true,isHosted:true);
						moduleRig.Show(_imagesDb.Anna);
						moduleRig.Select(0,_imagesDb.Mount.MountNum);
						Save(moduleRig.Window,"1-images-a-mount");
						using(ManualResetEventSlim holdReads=new ManualResetEventSlim()) {
							moduleRig.Practice!.HoldReads=holdReads;
							moduleRig.Module.SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,_imagesDb.Photo.DocNum));
							ReadingRig.Pump(700);
							Save(moduleRig.Window,"2-an-image-on-its-way");
							holdReads.Set();
							moduleRig.Practice.HoldReads=null;
							moduleRig.WaitShown();
						}
						moduleRig.Practice.IsDown=true;
						moduleRig.Module.SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,_imagesDb.Small.DocNum));
						ReadingRig.WaitUntil(() => moduleRig.NoticeOfImage?.Text.StartsWith("The image cannot be shown now.",StringComparison.Ordinal)==true,"the reason");
						Save(moduleRig.Window,"3-an-image-without-an-answer");
						moduleRig.Module.ModuleSelected(_imagesDb.Ben.PatNum);
						ReadingRig.WaitUntil(() => moduleRig.Notice!.Text.StartsWith("The images cannot be shown now.",StringComparison.Ordinal),"the reason");
						Save(moduleRig.Window,"4-a-patient-without-an-answer");
					});
					WindowRig.Run(() => {
						using ReadingRig readingRig=new ReadingRig(this,isApi:true);
						readingRig.Practice!.StatusFile=503;
						using FormImagePickerPatient formImagePickerPatient=new FormImagePickerPatient { PatientCur=_imagesDb.Anna,DocNumSelected=_imagesDb.Photo.DocNum,
							Access=new ImageAccess(ImageChosenFor.Email,_imagesDb.Anna.PatNum),StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0) };
						formImagePickerPatient.Show();
						ReadingRig.WaitUntil(() => ((ScreenNoticePanel)typeof(FormImagePickerPatient).GetField("_screenNoticePanel",FLAGS)!.GetValue(formImagePickerPatient)!).Text
							.StartsWith("This image cannot be shown now.",StringComparison.Ordinal),"the reason");
						Save(formImagePickerPatient,"5-choose-an-image-without-an-answer");
					});
				}
			}
			finally {
				ComputerPrefs.LocalComputer.Zoom=zoomOld;
			}
			Assert.AreEqual(12,Directory.GetFiles(folder,"*.png").Length);
		}

		[System.Runtime.InteropServices.DllImport("user32.dll")]
		private static extern bool PrintWindow(IntPtr hwnd,IntPtr hdc,uint flags);
		#endregion Pictures
	}
}
