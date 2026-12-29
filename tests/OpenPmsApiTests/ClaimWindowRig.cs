// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): a claim window far off the screen, read from a scratch database or from the stand-in of the OpenPMS API, and what it shows as text and as a picture.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	internal abstract class ClaimWindowRig:IDisposable {
		private ApiEventStream? _apiEventStream;
		protected readonly bool IsApi;
		public PatientsKit? Kit { get; private set; }
		public Form? WindowShown;
		///<summary>What a window threw while its messages were handled: the program would show it, and a test would only wait in vain.</summary>
		private Exception? _exceptionOfWindow;

		protected ClaimWindowRig(string dbName,bool isApi) {
			IsApi=isApi;
			WindowsFormsSynchronizationContext.AutoInstall=false;//as in the program, where what follows an await comes back to the window's thread; else each DoEvents takes the context away
			SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
			Application.ThreadException+=NoteException;
			ScratchDb.Connect(dbName);
		}

		///<summary>From now on the claims are read through the API. The facts have to be there already: they come from the database.</summary>
		protected void Route(Func<FakeApiServer,ScreenPractice> funcMakePractice) {
			Kit=new PatientsKit();
			ApiRouting.FuncIsRoutedOverride=x => false;
			ScreenPractice screenPractice=funcMakePractice(Kit.Server);
			_apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
			_apiEventStream.History.NotePosition(new ApiEventPosition("s1",screenPractice.Num,DateTimeOffset.Now),out _);
			ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(_apiEventStream);
			UsePracticeTime();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims;
		}

		///<summary>The made-up answers are written with it too. The class's cleanup takes it away again.</summary>
		public static void UsePracticeTime() {
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
		}

		protected static void SignIn() {
			Security.CurUser=null;//the kit's is not in the database
			Cache.Refresh(InvalidType.Security);
			Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
		}

		protected void ShowAway(Form form) {
			WindowShown=form;
			form.StartPosition=FormStartPosition.Manual;
			form.Location=new Point(-6000,0);
			form.ShowInTaskbar=false;
			form.Show();
		}

		public ScreenNoticePanel Notice => BPROCTests.WindowRig.Get<ScreenNoticePanel>(WindowShown!,"_screenNoticePanelReads");

		private void NoteException(object sender,ThreadExceptionEventArgs e) {
			_exceptionOfWindow??=e.Exception;
		}

		public void WaitUntil(Func<bool> func,string what) {
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
			while(!func()) {
				if(_exceptionOfWindow!=null) {
					Assert.Fail("Did not happen: "+what+". A window threw "+_exceptionOfWindow);
				}
				if(DateTime.Now>=dateTimeEnd) {
					Assert.Fail("Did not happen: "+what+". The windows say: "+string.Join(" | ",Application.OpenForms.Cast<Form>().SelectMany(ListNotices))+"\nAsked: "+string.Join(" | ",Kit==null ? new List<string>() : TakeCalls()));
				}
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		public static IEnumerable<string> ListNotices(Control control) {
			if(control is ScreenNoticePanel screenNoticePanel && screenNoticePanel.Visible) {
				yield return screenNoticePanel.Text;
			}
			foreach(string text in control.Controls.Cast<Control>().SelectMany(ListNotices)) {
				yield return text;
			}
		}

		public void Pump(int ms) {
			DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
			while(DateTime.Now<dateTimeEnd) {
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		///<summary>Everything the window shows, control by control and line by line.</summary>
		public string GetText() {
			List<string> listLines=new List<string>();
			void Add(Control control) {
				if(control is GridOD gridOD) {
					listLines.Add("== "+gridOD.Name+": "+string.Join(" | ",gridOD.Columns.Select(x => x.Heading)));
					listLines.AddRange(gridOD.ListGridRows.Select(x => string.Join(" | ",x.Cells.Select(y => y.Text+(y.ColorText.IsEmpty ? "" : " ("+y.ColorText.Name+")")))));
					listLines.Add("selected: "+string.Join(",",gridOD.SelectedIndices));
					return;
				}
				if(control is ScreenNoticePanel) {
					return;
				}
				string isChecked=control.GetType().GetProperty("Checked")?.GetValue(control)?.ToString()??"";
				string selected=control.GetType().GetMethod("GetStringSelectedItems",Type.EmptyTypes)?.Invoke(control,null)?.ToString()??"";
				string items=control is System.Windows.Forms.ListBox listBox ? string.Join(",",listBox.Items.Cast<object>())
					: control is OpenPmsDental.UI.ListBox listBoxOwn ? string.Join(",",Enumerable.Range(0,listBoxOwn.Items.Count).Select(x => listBoxOwn.Items.GetTextShowingAt(x))) : "";
				listLines.Add(control.Name+": "+control.Text+" "+isChecked+" "+selected+" "+items+(control.Visible ? "" : " (hidden)")+(control.Enabled ? "" : " (off)"));
				foreach(Control controlChild in control.Controls) {
					Add(controlChild);
				}
			}
			foreach(Control control in WindowShown!.Controls) {
				Add(control);
			}
			return string.Join("\n",listLines);
		}

		public Bitmap Draw() {
			Bitmap bitmap=new Bitmap(WindowShown!.Width,WindowShown.Height);
			WindowShown.DrawToBitmap(bitmap,new Rectangle(Point.Empty,WindowShown.Size));
			return bitmap;
		}

		///<summary>"": the same.</summary>
		public static string Compare(Bitmap bitmapA,Bitmap bitmapB) {
			int count=0;
			Rectangle rectangle=Rectangle.Empty;
			Assert.AreEqual(bitmapA.Size,bitmapB.Size);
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

		///<summary>"METHOD path" of every request since the last call, and forgets them.</summary>
		public List<string> TakeCalls() {
			List<string> listCalls=Kit!.Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)).ToList();
			Kit.Server.ClearRequests();
			return listCalls;
		}

		///<summary>The questions to the database that the action asks on this thread, each once: the monitor tells of it before and after.</summary>
		public static List<string> Listen(Action action) {
			List<string> listCommands=new List<string>();
			HashSet<DbQueryObj> hashSetTold=new HashSet<DbQueryObj>();
			QueryMonitor queryMonitor=new QueryMonitor { IsMonitoring=true };
			queryMonitor.Fired+=e => {
				if(e.Tag is DbQueryObj dbQueryObj) {
					lock(listCommands) {
						if(!hashSetTold.Add(dbQueryObj)) {
							return;
						}
						listCommands.Add(dbQueryObj.Command);
					}
				}
			};
			QueryMonitor.Monitor=queryMonitor;
			try {
				action();
			}
			finally {
				QueryMonitor.Monitor=null;//this thread's own
			}
			return listCommands;
		}

		public void Dispose() {
			Application.ThreadException-=NoteException;
			WindowShown?.Dispose();
			ApiScreenSurroundings.FuncGetStreamOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			_apiEventStream?.Dispose();
			Kit?.Dispose();
			SynchronizationContext.SetSynchronizationContext(null);
			WindowsFormsSynchronizationContext.AutoInstall=true;
		}
	}
}
