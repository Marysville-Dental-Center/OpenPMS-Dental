// READS-APPT (docs/port-notes/READS-APPT.md, part 4) and READS-RECALLS (docs/port-notes/READS-RECALLS.md): what the tests of the list windows share: the program on a scratch database with one of the two ways to
// read, the stand-in of the API's lists, and the comparison of both. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	///<summary>The list operations. A test says which rows each has; a filter is only recorded in the request.</summary>
	internal sealed class ListsPractice:ScreenPractice {
		public const string WORKLIST="/api/v1/appointments/Worklist";
		public const string CONFIRMATIONS="/api/v1/appointments/Confirmations";
		public const string RECALLS="/api/v1/recalls/List";
		public const string REMINDERS="/api/v1/recalls/Reminders";
		public const string REACTIVATIONS="/api/v1/reactivations/List";
		public const string LABCASES="/api/v1/labcases/ByAppointment";
		public Dictionary<string,Func<Dictionary<string,string>,JsonObject>> DictLists { get; }=new Dictionary<string,Func<Dictionary<string,string>,JsonObject>>();
		///<summary>The list inside a save's answer.</summary>
		public string PathInSaves="";
		private static readonly AsyncLocal<bool> _isFromDatabase=new AsyncLocal<bool>();

		///<summary>Whether whoever asks now is the test or its stand-in. The rig's switch of the area's reads is off for them: the window's own readers ask the API, and are counted.</summary>
		public static bool IsFromDatabase => _isFromDatabase.Value;

		///<summary>What the test itself reads of the scratch database with the program's readers, while the program's windows read through the API.</summary>
		public static T FromDatabase<T>(Func<T> func) {
			bool isBefore=_isFromDatabase.Value;
			_isFromDatabase.Value=true;
			try {
				return func();
			}
			finally {
				_isFromDatabase.Value=isBefore;
			}
		}

		public static void FromDatabase(Action action) {
			FromDatabase(() => {
				action();
				return true;
			});
		}

		public ListsPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
		}

		protected override bool IsOfScreen(string path) {
			return DictLists.ContainsKey(path);
		}

		protected override JsonObject Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			return FromDatabase(() => DictLists[path=="" ? PathInSaves : path](dictQuery));
		}

		///<summary>With the first rows from Offset on, as many as a page has.</summary>
		public static JsonObject MakePage(Dictionary<string,string> dictQuery,List<JsonObject> listRows,int countPage=1000) {
			int offset=int.Parse(dictQuery.GetValueOrDefault("Offset","0"));
			return new JsonObject { ["Items"]=ToArray(listRows.Skip(offset).Take(countPage)),["Next"]=listRows.Count>offset+countPage ? "/next" : null,["Count"]=listRows.Count,
				["ServerDateTime"]="2026-12-28T09:00:00Z" };
		}
	}

	///<summary>The program with one of the two ways to read an area's lists.</summary>
	internal class ListWindowRig:IDisposable {
		public readonly AppointmentsApiKit? Kit;
		public readonly ListsPractice Practice=null!;
		private readonly ApiEventStream? _apiEventStream;

		public ListWindowRig(string dbName,ApiArea apiArea,bool isApi) {
			ScratchDb.Connect(dbName);
			if(isApi) {
				Kit=new AppointmentsApiKit();
				Practice=new ListsPractice(Kit.Server);
				_apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
				_apiEventStream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.Now),out _);
				ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(_apiEventStream);
				PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
				ApiRouting.FuncIsReadRoutedOverride=x => x==apiArea && !ListsPractice.IsFromDatabase;
				if(apiArea!=ApiArea.Appointments) {
					ApiRouting.FuncIsRoutedOverride=x => x==apiArea;
				}
				ApiRecalls.FuncGetSessionOverride=ApiRows.FuncGetSessionOverride;
				ApiStatements.FuncGetSessionOverride=ApiRows.FuncGetSessionOverride;
			}
			Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
		}

		public void Happens(string type,long patNum) {
			ApiEvent apiEvent=new ApiEvent { EventNum=Practice.Change(),Type=type,PatNum=patNum };
			if(_apiEventStream!.History.Add(apiEvent,out _)) {
				WindowRig.Get<List<IApiEventFollower>>(_apiEventStream,"_listFollowers").ToList().ForEach(x => x.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1")));
			}
		}

		///<summary>Method, operation's path and filters of what was sent, and forgets them.</summary>
		public string TakeAsked() {
			string asked=string.Join("\n",Kit!.Server.GetRequests().Select(x => (x.Method=="GET" ? "" : x.Method+" ")+Uri.UnescapeDataString(x.PathAndQuery).Substring("/api/v1".Length)));
			Kit.Server.ClearRequests();
			return asked;
		}

		public void Dispose() {
			ApiScreenSurroundings.FuncGetStreamOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiRecalls.FuncGetSessionOverride=null;
			ApiStatements.FuncGetSessionOverride=null;
			_apiEventStream?.Dispose();
			Kit?.Dispose();
		}

		public static void WaitUntil(Func<bool> func,string what) {
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
			while(!func()) {
				Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what);
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		public static void Pump(int ms=100) {
			DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
			while(DateTime.Now<dateTimeEnd) {
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		///<summary>Opens the window without showing it. Returns the message boxes that came.</summary>
		public static List<string> InWindow<T>(Func<T> funcMake,string methodLoad,Action<T> action) where T:Form {
			return WindowRig.Run(() => {
				using T form=funcMake();
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				WindowRig.Call(form,methodLoad);
				action(form);
			});
		}

		///<summary>Presses the buttons while the list that the window asked for is on its way, and asserts that each only says so: nothing is printed or sent of a list that is not there.</summary>
		public void AssertWaitsForItsList<T>(Func<T> funcMake,string methodLoad,Action<T> actionSet,string fieldList,string methodFill,params string[] arrayMethods) where T:Form {
			List<string> listMessages=InWindow(funcMake,methodLoad,form => {
				actionSet(form);
				WindowRig.Call(form,methodFill);
				object apiListWindow=WindowRig.Get<object>(form,fieldList);
				ScreenLoadState GetState() => (ScreenLoadState)apiListWindow.GetType().GetProperty("State")!.GetValue(apiListWindow)!;
				WaitUntil(() => GetState()==ScreenLoadState.Shown,"the list");
				Pump(300);
				using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
				Practice.HoldReads=manualResetEventSlim;
				apiListWindow.GetType().GetMethod("Forget")!.Invoke(apiListWindow,null);//as Refresh does
				WindowRig.Call(form,methodFill);
				Assert.AreNotEqual(ScreenLoadState.Shown,GetState());
				foreach(string method in arrayMethods) {
					WindowRig.Call(form,method);
				}
				Practice.HoldReads=null;
				manualResetEventSlim.Set();
				WaitUntil(() => GetState()==ScreenLoadState.Shown,"the list again");
				Pump(300);
			});
			Assert.AreEqual(arrayMethods.Length,listMessages.Count(x => x.Contains("The list is still loading.",StringComparison.Ordinal)),typeof(T).Name+": "+string.Join("/",listMessages));
		}

		public static List<string> GetRows(GridOD grid) {
			return grid.ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text))).ToList();
		}

		///<summary>The rows of the same window, read from the database and from the API; the two are the same. Returns them, and what the API was asked.</summary>
		public static (List<string> listRows,string asked) CompareBoth<T>(Func<bool,ListWindowRig> funcMakeRig,Func<T> funcMake,string methodLoad,string gridName,string methodFill,Action<T> actionSet,string path,
			Func<Dictionary<string,string>,JsonObject> funcMakeList) where T:Form
		{
			List<string>[] arrayRows=new List<string>[2];
			string asked="";
			for(int i=0;i<2;i++) {
				using ListWindowRig rig=funcMakeRig(i==1);
				if(i==1) {
					rig.Practice.DictLists[path]=funcMakeList;
				}
				InWindow(funcMake,methodLoad,form => {
					actionSet(form);
					Pump(300);//what the window asked when it was opened
					rig.Kit?.Server.ClearRequests();
					WindowRig.Call(form,methodFill);
					GridOD grid=WindowRig.Get<GridOD>(form,gridName);
					if(i==1) {
						Pump(300);
						WaitUntil(() => grid.ListGridRows.Count>0,"the list");
					}
					arrayRows[i]=GetRows(grid);
					if(i==1) {
						asked=rig.TakeAsked();
					}
				});
			}
			CollectionAssert.AreEqual(arrayRows[0],arrayRows[1],"Database:\n"+string.Join("\n",arrayRows[0])+"\nAPI:\n"+string.Join("\n",arrayRows[1]));
			return (arrayRows[1],asked);
		}
	}
}
