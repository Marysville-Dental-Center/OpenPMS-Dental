// SCRIBE-1c (docs/specs/scribe-1-dictation.md, sections 2, 4 and 5; docs/specs/ui-organization.md #77 and #78): where dictation shows in the program's
// WinForms windows, at 100% and 150%: the Group Note, Append Note and Edit Procedure windows, the right-click menu of a group note typed in Progress
// Notes, and the main toolbar; each before (no dictation: the practice has not turned it on, which looks as the program did before it) and after, and
// Group Note with Dictate greyed. Drawn on DocScreenshots' fictional practice in a scratch database. The WPF windows (Dictation, Dictations) are drawn
// by tests/OpenPmsApiTests/DictationWindowGallery.cs. Opt-in: OPMS_DICTATION_GALLERY names the folder. Nothing is shown. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using UiRefreshTests.Scan;
using UiRefreshTests.UiEntryPoints;

namespace UiRefreshTests {
	[TestClass]
	public class DictationGallery {
		public const string VARIABLE_FOLDER="OPMS_DICTATION_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestMethod]
		public void Gallery_NoteWindowsAndToolbar_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			foreach(string side in new[] { "before","after" }) {
				Directory.CreateDirectory(Path.Combine(folder,side));
			}
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo? cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					long patNum=docSampleData.PatNumSelected;
					FormOpenDental.PatNumCur=patNum;
					List<Procedure> listVisit=Procedures.Refresh(patNum).FindAll(x => x.ProcStatus==ProcStat.C && x.ProcDate==new DateTime(2025,12,9));
					long procNumGroup=FB2aScreenshots.InsertGroupNote(listVisit);
					Patient patient=Patients.GetPat(patNum);
					Family family=Patients.GetFamily(patNum);
					List<string> listToolBar=UiEntryPointTests.ReadMainToolBar(RepoPaths.Root());
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix="-"+(scale==1f ? "100" : "150");
							foreach(bool isAfter in new[] { false,true }) {
								string side=isAfter ? "after" : "before";
								using DictationHost? dictationHost=isAfter ? MakeHost(isAnswering:true) : null;
								FB3Gallery.Save(folder,side+"/note-group-note"+suffix,listSaved,listFailed,() => DrawGroupNote(procNumGroup,dictationHost,scale));
								FB3Gallery.Save(folder,side+"/note-append-note"+suffix,listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormProcNoteAppend {
									ProcedureCur=Procedures.GetOneProc(procNumGroup,true),FuncDictationHost=() => dictationHost },scale));
								FB3Gallery.Save(folder,side+"/note-edit-procedure"+suffix,listSaved,listFailed,
									() => FB3Gallery.DrawDialogAt(new FormProcEdit(Procedures.GetOneProc(listVisit[0].ProcNum,true),patient.Copy(),family) {
										FuncDictationHost=() => dictationHost },scale));
								FB3Gallery.Save(folder,side+"/note-progress-notes-menu"+suffix,listSaved,listFailed,() => DrawNoteMenu(patNum,scale,procNumGroup,dictationHost));
								FB3Gallery.Save(folder,side+"/main-toolbar"+suffix,listSaved,listFailed,() => UiOrgGallery.DrawToolBar(
									listToolBar.Where(x => isAfter || !x.EndsWith("AddDictationsButton",StringComparison.Ordinal)).ToList(),scale));
							}
							using DictationHost dictationHostDown=MakeHost(isAnswering:false);
							FB3Gallery.Save(folder,"after/note-group-note-not-answering"+suffix,listSaved,listFailed,
								() => DrawGroupNote(procNumGroup,dictationHostDown,scale));
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(20));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				FormOpenDental.PatNumCur=0;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
			Assert.AreEqual(22,listSaved.Count);
		}

		///<summary>A host for which dictation is turned on, with nothing behind it: no API, no microphone, no keyboard.</summary>
		private static DictationHost MakeHost(bool isAnswering) {
			SpeechSetup speechSetup=SpeechSetup.ForTests(DictationFolder.ForTests(@"\\files.example.com\dictation"),hasTranscriber:false,hasDevices:false,
				isAnswering:isAnswering);
			Func<ApiSession> funcSession=() => throw new InvalidOperationException("The gallery asks no API.");
			DictationHost dictationHost=new DictationHost(new DictationHostParts(() => funcSession,new DictationRecords(),new Nothing(),new Nothing(),
				() => throw new InvalidOperationException("The gallery records nothing."),(x,y) => speechSetup,
				() => new DictationOutbox(Path.Combine(Path.GetTempPath(),"OpmsDictationGalleryNone"),"api.example.com",1,TimeProvider.System,x => { }))
			{
				FuncUser=() => (1,0),ActionBackground=x => x(),ActionLog=x => { },
			},new Nothing());
			dictationHost.Start();
			return dictationHost;
		}

		private static Bitmap DrawGroupNote(long procNumGroup,DictationHost? dictationHost,float scale) {
			List<ProcGroupItem> listProcGroupItems=ProcGroupItems.GetForGroup(procNumGroup);
			return FB3Gallery.DrawDialogAt(new FormProcGroup { ProcedureGroup=Procedures.GetOneProc(procNumGroup,true),ListProcGroupItems=listProcGroupItems,
				ListProcedures=listProcGroupItems.Select(x => Procedures.GetOneProc(x.ProcNum,false)).ToList(),FuncDictationHost=() => dictationHost },scale);
		}

		///<summary>The Chart with the group note opened for typing and the typing box's right-click menu, as FB4eGallery draws it.</summary>
		private static Bitmap DrawNoteMenu(long patNum,float scale,long procNumGroup,DictationHost? dictationHost) {
			Bitmap? bitmapMenu=null;
			Point pointMenu=Point.Empty;
			Bitmap bitmapModule=FB3Gallery.DrawChart(patNum,scale,controlChart => {
				if(dictationHost!=null) {
					controlChart.StartDictation(dictationHost);
				}
				GridOld gridProg=FB3Gallery.GetGridProg(controlChart);
				int rowIndex=(int)typeof(ControlChart).GetMethod("NoteRow_FindRowIndex",FLAGS)!.Invoke(controlChart,new object[] { procNumGroup })!;
				Rectangle rectangleNote=gridProg.GetRowNoteBounds(rowIndex,gridProg.NoteSpanStart);
				Point pointClick=new Point(rectangleNote.Left+rectangleNote.Width/3,rectangleNote.Top+rectangleNote.Height/2);
				typeof(ControlChart).GetMethod("NoteRow_Open",FLAGS)!.Invoke(controlChart,new object[] { rowIndex,pointClick });
				DocScreenshots.Settle();
				Control textNote=(Control)typeof(ControlChart).GetField("_textNoteRow",FLAGS)!.GetValue(controlChart)!;
				ContextMenuStrip contextMenuStrip=textNote.ContextMenuStrip!;
				Point pointInBox=new Point(textNote.Width/3,Math.Min(textNote.Height/2,(int)Math.Round(8*scale)));
				contextMenuStrip.Show(textNote,pointInBox);
				Application.DoEvents();
				try {
					bitmapMenu=new Bitmap(contextMenuStrip.Width,contextMenuStrip.Height,PixelFormat.Format24bppRgb);
					contextMenuStrip.DrawToBitmap(bitmapMenu,new Rectangle(Point.Empty,bitmapMenu.Size));
				}
				finally {
					contextMenuStrip.Close();
				}
				Point pointBox=DesignSheetWindows.GetBoundsIn(textNote,controlChart.Parent).Location;
				pointMenu=new Point(pointBox.X+pointInBox.X,pointBox.Y+pointInBox.Y);
			});
			Assert.IsNotNull(bitmapMenu);
			using(bitmapMenu)
			using(Graphics g=Graphics.FromImage(bitmapModule)) {
				g.DrawImage(bitmapMenu,pointMenu.X,pointMenu.Y,bitmapMenu.Width,bitmapMenu.Height);
			}
			return bitmapModule;
		}

		///<summary>No main window, no microphone and no buttons.</summary>
		private sealed class Nothing:IDictationDesk,IDictationMicrophones,IDictationButtonSource {
			public event Action<DictationButtonPress>? Pressed {
				add { }
				remove { }
			}
			public long PatNumSelected => 0;
			public Form? GetBlockingWindow(out string title) {
				title="";
				return null;
			}
			public IDictationWindow OpenWindow(DictationWindowOptions dictationWindowOptions) => throw new InvalidOperationException("The gallery opens no window.");
			public void SetToolbar(string text) { }
			public void ShowMessage(string text) { }
			public void OpenPatientChart(long patNum) { }
			public string PrepareNote(DictationTarget dictationTarget) => "";
			public Form? GetActiveWindow() => null;
			public bool OpenNote(DictationTarget dictationTarget,DictationOpenAs dictationOpenAs,Action<IDictationNotePlace> actionShown,Form? formOwner=null) => false;
			public bool OpenNewNote(DictationProcedure dictationProcedure,Action<IDictationNotePlace> actionShown,Form? formOwner) => false;
			public IPerioVoicePlace? OpenPerioChart(long patNum) => null;
			public IObservationPlace? OpenObservations(long patNum) => null;

			public AutoNote? PickTemplate(Form? formOwner) {
				return null;
			}

			public void ShowMyDictations(MyDictationsUi myDictationsUi) { }
			public void RefreshMyDictations() { }
			public void CloseMyDictations() { }
			public List<DictationMicrophone> GetMicrophones() => new List<DictationMicrophone>();
			public void SetDevices(IReadOnlyCollection<string>? deviceKeys) { }
			public void Dispose() { }
		}
	}
}
