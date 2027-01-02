// API-READS, piece G4 (docs/specs/api-reads.md, sections 4.3 and 4.4; docs/port-notes/READS-G4.md): the events followed by number. What an event is compared with, which events are kept and for how
// long, and the stream: "up to N", a cut, a stream that stays behind, a reset, another series, the computer that slept. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiEventsFollowedTests {
		private static readonly ApiScreenScope _apiScreenScopeAll=new ApiScreenScope();
		private readonly TimersClock _clock=new TimersClock();

		internal static void WaitUntil(Func<bool> func,string what) {
			DateTime dateTimeEnd=DateTime.UtcNow+TimeSpan.FromSeconds(10);
			while(!func()) {
				if(DateTime.UtcNow>dateTimeEnd) {
					Assert.Fail("Timed out waiting: "+what);
				}
				Thread.Sleep(2);
			}
		}

		private static ApiEvent MakeEvent(long num,string type="patient.updated",long? patNum=null) {
			return new ApiEvent { EventNum=num,Type=type,PatNum=patNum };
		}

		private static ApiEventPosition UpTo(long num,string series="s1") {
			return new ApiEventPosition(series,num,DateTimeOffset.UnixEpoch);
		}

		#region The lines
		private static ApiEvent? Read(string text,out bool isReset,out ApiEventPosition? apiEventPosition) {
			ApiEventParser apiEventParser=new ApiEventParser();
			ApiEvent? apiEvent=null;
			isReset=false;
			apiEventPosition=null;
			foreach(string line in (text+"\n").Split('\n')) {
				apiEvent=apiEventParser.ReadLine(line,out isReset,out apiEventPosition);
			}
			return apiEvent;
		}

		[TestMethod]
		public void Parser_ReadsUpToN() {
			Assert.IsNull(Read("id: 81240\nevent: position\ndata: {\"Series\":\"7f3a9c21\",\"EventNum\":81240,\"ServerDateTime\":\"2026-12-10T09:00:00Z\"}",out bool isReset,out ApiEventPosition? apiEventPosition));
			Assert.IsFalse(isReset);
			Assert.AreEqual("7f3a9c21",apiEventPosition!.Series);
			Assert.AreEqual(81240L,apiEventPosition.EventNum);
			Assert.AreEqual(new DateTimeOffset(2026,12,10,9,0,0,TimeSpan.Zero),apiEventPosition.ServerDateTime);
			//No event yet: number 0.
			Read("id: 0\nevent: position\ndata: {\"Series\":\"a\",\"EventNum\":0,\"ServerDateTime\":\"2026-12-10T09:00:00Z\"}",out _,out apiEventPosition);
			Assert.AreEqual(0L,apiEventPosition!.EventNum);
		}

		[TestMethod]
		public void Parser_RefusesABrokenUpToNAndPassesOverWhatIsNewer() {
			foreach(string text in new[] {
				"id: 5\nevent: position\ndata: {\"Series\":\"a\",\"EventNum\":6,\"ServerDateTime\":\"2026-12-10T09:00:00Z\"}",
				"id: 5\nevent: position\ndata: {\"Series\":\"\",\"EventNum\":5,\"ServerDateTime\":\"2026-12-10T09:00:00Z\"}",
				"id: 5\nevent: position\ndata: {\"Series\":\"a.b\",\"EventNum\":5,\"ServerDateTime\":\"2026-12-10T09:00:00Z\"}",
				"id: 5\nevent: position\ndata: {\"Series\":\""+new string('a',ApiAsOf.MaxSeriesChars+1)+"\",\"EventNum\":5,\"ServerDateTime\":\"2026-12-10T09:00:00Z\"}",
				"id: 5\nevent: position\ndata: {\"EventNum\":5}",
				"id: x\nevent: position\ndata: {\"Series\":\"a\",\"EventNum\":5,\"ServerDateTime\":\"2026-12-10T09:00:00Z\"}",
			}) {
				Assert.ThrowsExactly<ApiEventStreamException>(() => Read(text,out _,out _),text);
			}
			Assert.IsNull(Read("event: greeting\ndata: whatever",out bool isReset,out ApiEventPosition? apiEventPosition));
			Assert.IsFalse(isReset);
			Assert.IsNull(apiEventPosition);
		}

		[TestMethod]
		public void Parser_ReadsTypesAndDaysWholeOrNotAtAll() {
			ApiEvent Get(string more) {
				return Read("id: 5\nevent: appointment.updated\ndata: {\"EventNum\":5,\"Type\":\"appointment.updated\",\"ServerDateTime\":\"2026-12-10T09:00:00Z\""+more+"}",out _,out _)!;
			}
			CollectionAssert.AreEqual(new[] { new DateTime(2026,12,10),new DateTime(2026,12,11) },Get(",\"Days\":[\"2026-12-10\",\"2026-12-11\"]").Days!.ToList());
			CollectionAssert.AreEqual(new[] { "patient.*","claim.updated" },Get(",\"Types\":[\"patient.*\",\"claim.updated\"]").Types!.ToList());
			//One day that can't be read: then the days are not known, and never only the others.
			foreach(string more in new[] { "",",\"Days\":null",",\"Days\":[]",",\"Days\":[\"2026-12-10\",\"soon\"]",",\"Days\":[1]",",\"Days\":\"2026-12-10\"",
				",\"Days\":["+string.Join(",",Enumerable.Repeat("\"2026-12-10\"",401))+"]" })
			{
				Assert.IsNull(Get(more).Days,more);
			}
			foreach(string more in new[] { "",",\"Types\":null",",\"Types\":[]",",\"Types\":[\"patient.*\",\"*\"]" }) {
				Assert.IsNull(Get(more).Types,more);
			}
			CollectionAssert.AreEqual(new long[] { 0,12 },Get(",\"TaskListNums\":[0,12]").TaskListNums!.ToList());
			foreach(string more in new[] { "",",\"TaskListNums\":null",",\"TaskListNums\":[]",",\"TaskListNums\":[12,\"13\"]",",\"TaskListNums\":[1.5]",",\"TaskListNums\":12",
				",\"TaskListNums\":["+string.Join(",",Enumerable.Repeat("12",401))+"]" })
			{
				Assert.IsNull(Get(more).TaskListNums,more);
			}
			Assert.AreEqual(5L,Get(",\"UserNum\":5").UserNum);
			Assert.IsNull(Get("").UserNum);
			CollectionAssert.AreEqual(new long[] { 3,4 },Get(",\"EmailAddressNums\":[3,4]").EmailAddressNums!.ToList());
			Assert.AreEqual(0,Get(",\"EmailAddressNums\":[]").EmailAddressNums!.Count,"None of this user's, which is not the same as not known.");
			foreach(string more in new[] { "",",\"EmailAddressNums\":null",",\"EmailAddressNums\":[3,\"4\"]",",\"EmailAddressNums\":["+string.Join(",",Enumerable.Repeat("3",401))+"]" }) {
				Assert.IsNull(Get(more).EmailAddressNums,more);
			}
		}
		#endregion

		#region Which events concern which screen
		[TestMethod]
		public void AnEventIsComparedWithWhatTheSpecificationNames() {
			ApiChangedBy apiChangedBy=new ApiChangedBy(new[] {
				new ApiChangedByEvents(ApiChangedByMember.PatNum,"patient.*"),
				new ApiChangedByEvents(ApiChangedByMember.Day,"appointment.*","schedule.updated"),
				new ApiChangedByEvents(ApiChangedByMember.ClinicNum,"operatory.*"),
				new ApiChangedByEvents(ApiChangedByMember.All,"definition.*"),
			});
			ApiScreenScope apiScreenScope=new ApiScreenScope(new long[] { 7,8 },new DateTime(2026,12,10),new DateTime(2026,12,12),new long[] { 3 });
			bool Is(string type,long? patNum=null,long? clinicNum=null,params int[] days) {
				return apiChangedBy.IsConcerned(new ApiEvent { Type=type,PatNum=patNum,ClinicNum=clinicNum,Days=days.Length==0 ? null : days.Select(x => new DateTime(2026,12,x)).ToArray() },apiScreenScope);
			}
			Assert.IsTrue(Is("patient.updated",patNum:7));
			Assert.IsFalse(Is("patient.updated",patNum:9));
			Assert.IsTrue(Is("appointment.updated",patNum:9,days:10));
			Assert.IsTrue(Is("appointment.updated",patNum:9,days:12));
			Assert.IsTrue(Is("schedule.updated",days:new[] { 1,11 }),"The old day or the new one.");
			Assert.IsFalse(Is("appointment.updated",patNum:7,days:new[] { 9,13 }),"Compared by day only.");
			Assert.IsTrue(Is("operatory.updated",clinicNum:3));
			Assert.IsFalse(Is("operatory.updated",clinicNum:0));
			Assert.IsTrue(Is("definition.updated",patNum:9,clinicNum:9));
			Assert.IsFalse(Is("schedule.created"));
			Assert.IsFalse(Is("patientnote.updated"));
			//Without the member to compare it concerns.
			Assert.IsTrue(Is("patient.updated"));
			Assert.IsTrue(Is("patient.updated",patNum:0));
			Assert.IsTrue(Is("appointment.updated"));
			Assert.IsTrue(Is("operatory.updated"));
			//So it does when the screen doesn't know its own.
			Assert.IsTrue(apiChangedBy.IsConcerned(new ApiEvent { Type="patient.updated",PatNum=9 },_apiScreenScopeAll));
			Assert.IsTrue(apiChangedBy.IsConcerned(new ApiEvent { Type="appointment.updated",Days=new[] { new DateTime(2020,1,1) } },_apiScreenScopeAll));
			Assert.IsTrue(apiChangedBy.IsConcerned(new ApiEvent { Type="operatory.updated",ClinicNum=9 },_apiScreenScopeAll));
			//Another answer, other patients; the days stay.
			Assert.IsTrue(apiChangedBy.IsConcerned(new ApiEvent { Type="patient.updated",PatNum=9 },apiScreenScope.WithPatients(new long[] { 9 })));
			Assert.IsFalse(apiChangedBy.IsConcerned(new ApiEvent { Type="appointment.updated",Days=new[] { new DateTime(2020,1,1) } },apiScreenScope.WithPatients(new long[] { 9 })));
			Assert.IsFalse(apiChangedBy.IsConcerned(new ApiEvent { Type="operatory.updated",ClinicNum=9 },apiScreenScope.WithPatients(new long[] { 9 })));
		}

		[TestMethod]
		public void AnEventOfATask_IsComparedWithTheListsAndTheUsersThatTheAnswerShows() {
			ApiChangedBy apiChangedBy=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.TaskListNum,"task.updated"),new ApiChangedByEvents(ApiChangedByMember.UserNum,"task.unread.updated") });
			ApiScreenScope apiScreenScope=new ApiScreenScope(new long[] { 7 },taskListNums:new long[] { 12 });
			bool OfLists(ApiScreenScope apiScreenScopeOne,params long[] taskListNums) {
				return apiChangedBy.IsConcerned(new ApiEvent { Type="task.updated",PatNum=9,TaskListNums=taskListNums.Length==0 ? null : taskListNums },apiScreenScopeOne);
			}
			bool OfUser(ApiScreenScope apiScreenScopeOne,long? userNum) {
				return apiChangedBy.IsConcerned(new ApiEvent { Type="task.unread.updated",TaskListNums=new long[] { 99 },UserNum=userNum },apiScreenScopeOne);
			}
			Assert.IsTrue(OfLists(apiScreenScope,3,12),"The old list or the new one.");
			Assert.IsFalse(OfLists(apiScreenScope,3,0));
			Assert.IsTrue(OfLists(apiScreenScope),"Not known: any list.");
			Assert.IsTrue(OfLists(_apiScreenScopeAll,3));
			Assert.IsTrue(OfUser(apiScreenScope,5),"The screen does not say whose marks it shows.");
			//What the answer says takes the place of what was asked for; what it does not say stays.
			ApiScreenScope apiScreenScopeAnswer=apiScreenScope.WithAnswer(null,new long[] { 0,3 },new long[] { 5 });
			Assert.IsTrue(OfLists(apiScreenScopeAnswer,0),"The main trunk.");
			Assert.IsFalse(OfLists(apiScreenScopeAnswer,12));
			Assert.IsTrue(OfUser(apiScreenScopeAnswer,5));
			Assert.IsFalse(OfUser(apiScreenScopeAnswer,6));
			Assert.IsTrue(OfUser(apiScreenScopeAnswer,null),"Anybody's.");
			Assert.IsTrue(OfLists(apiScreenScope.WithAnswer(new long[] { 9 },null,null),12));
			Assert.IsFalse(OfLists(apiScreenScope.WithAnswer(new long[] { 9 },null,null),3));
			Assert.IsFalse(OfUser(apiScreenScope.WithAnswer(null,null,new long[0]),5),"Nobody's marks are shown.");
		}

		///<summary>When: an entry that counts only while a parameter was sent or a preference is on.</summary>
		[TestMethod]
		public void AnEntryWithWhen_CountsOnlyWhileOneOfItsNamesHolds() {
			ApiChangedBy apiChangedBy=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"recall.*"),
				new ApiChangedByEvents(ApiChangedByMember.PatNum,"appointment.*") { When=new[] { "ConflictingTypesOnly","RecallExcludeIfAnyFutureAppt" } } },preferences:new[] { "RecallExcludeIfAnyFutureAppt" });
			ApiScreenScope apiScreenScope=new ApiScreenScope(new long[] { 7 });
			ApiScreenScope apiScreenScopeNone=apiScreenScope.WithRequest(new[] { "ClinicNums" },x => false);
			ApiScreenScope apiScreenScopeSent=apiScreenScope.WithRequest(new[] { "ConflictingTypesOnly" },x => false);
			bool Is(ApiScreenScope apiScreenScopeOne,long patNum=7,string type="appointment.updated") {
				return apiChangedBy.IsConcerned(new ApiEvent { Type=type,PatNum=patNum },apiScreenScopeOne);
			}
			Assert.IsFalse(Is(apiScreenScopeNone));
			Assert.IsTrue(Is(apiScreenScopeNone,type:"recall.updated"),"An entry without When always counts.");
			Assert.IsTrue(Is(apiScreenScopeSent));
			Assert.IsFalse(Is(apiScreenScopeSent,patNum:8),"It is still compared.");
			Assert.IsTrue(Is(apiScreenScope.WithRequest(new string[0],x => x=="RecallExcludeIfAnyFutureAppt")),"The preference is on.");
			Assert.IsFalse(Is(apiScreenScope.WithRequest(new[] { "RecallExcludeIfAnyFutureAppt" },x => false)),"A preference is not a parameter.");
			//The answer's patients change nothing of it.
			Assert.IsFalse(Is(apiScreenScopeNone.WithAnswer(new long[] { 8 },null,null),patNum:8));
			Assert.IsTrue(Is(apiScreenScopeSent.WithAnswer(new long[] { 8 },null,null),patNum:8));
			//Not known: it counts.
			Assert.IsTrue(Is(apiScreenScope));
			Assert.IsTrue(Is(apiScreenScope.WithRequest(new string[0],null)));
			Assert.IsTrue(Is(apiScreenScope.WithRequest(null,x => false)));
			Assert.IsTrue(Is(apiScreenScope.WithRequest(new string[0],x => throw new InvalidOperationException())));
			//Something unknown changed.
			ApiEvent apiEventUnknown=new ApiEvent { Type=ApiChangedBy.TypeChangesUnknown,Types=new[] { "appointment.*" } };
			Assert.IsFalse(apiChangedBy.IsConcerned(apiEventUnknown,apiScreenScopeNone));
			Assert.IsTrue(apiChangedBy.IsConcerned(apiEventUnknown,apiScreenScopeSent));
		}

		///<summary>WhenParts: where the server decides which parts there are, the answer says it, and the next one says it anew.</summary>
		[TestMethod]
		public void AnEntryWithParts_CountsOnlyWhileTheAnswerHasOneOfThem() {
			ApiChangedBy apiChangedBy=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"claim.*") { WhenParts=new[] { "Texts","Coverages" } } });
			ApiScreenScope apiScreenScope=new ApiScreenScope(new long[] { 7 }).WithRequest(new[] { "SheetDefNum" },x => false);
			bool Is(ApiScreenScope apiScreenScopeOne,long patNum=7) => apiChangedBy.IsConcerned(new ApiEvent { Type="claim.updated",PatNum=patNum },apiScreenScopeOne);
			Assert.IsFalse(Is(apiScreenScope.WithParts(new[] { "ToothChart" })));
			Assert.IsFalse(Is(apiScreenScope.WithParts(new string[0])));
			ApiScreenScope apiScreenScopeParts=apiScreenScope.WithParts(new[] { "ToothChart","Coverages" });
			Assert.IsTrue(Is(apiScreenScopeParts));
			Assert.IsFalse(Is(apiScreenScopeParts,patNum:8),"It is still compared.");
			Assert.IsTrue(Is(apiScreenScopeParts.WithAnswer(new long[] { 8 },null,null),patNum:8),"The patients change nothing of it.");
			Assert.IsFalse(Is(apiScreenScopeParts.WithParts(new[] { "ToothChart" })),"Another layout.");
			Assert.IsTrue(Is(apiScreenScope),"No answer yet: not known, so it counts.");
			ApiChangedBy apiChangedByEither=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"claim.*") { When=new[] { "SheetDefNum" },WhenParts=new[] { "Coverages" } } });
			Assert.IsTrue(apiChangedByEither.IsConcerned(new ApiEvent { Type="claim.updated",PatNum=7 },apiScreenScope.WithParts(new[] { "ToothChart" })),"The parameter was sent.");
		}

		///<summary>By: Key, and By: UserNum where the answer names no users.</summary>
		[TestMethod]
		public void AnEventIsComparedWithTheRecordAskedForAndWithTheCaller() {
			ApiChangedByEvents[] arrayEvents={ new ApiChangedByEvents(ApiChangedByMember.Key,"statement.*"),new ApiChangedByEvents(ApiChangedByMember.UserNum,"task.unread.updated") };
			ApiScreenScope apiScreenScope=new ApiScreenScope(new long[] { 7 }).WithRequest(key:12,userNumCaller:5);
			bool OfKey(ApiScreenScope apiScreenScopeOne,long? key) {
				return new ApiChangedBy(arrayEvents).IsConcerned(new ApiEvent { Type="statement.updated",Key=key,PatNum=7 },apiScreenScopeOne);
			}
			Assert.IsTrue(OfKey(apiScreenScope,12));
			Assert.IsFalse(OfKey(apiScreenScope,13),"Another record of the same patient.");
			Assert.IsTrue(OfKey(apiScreenScope,null));
			Assert.IsTrue(OfKey(_apiScreenScopeAll,13));
			Assert.IsFalse(OfKey(apiScreenScope.WithAnswer(new long[] { 9 },null,null),13));
			bool OfUser(bool isUserOfCaller,ApiScreenScope apiScreenScopeOne,long? userNum) {
				return new ApiChangedBy(arrayEvents,isUserOfCaller:isUserOfCaller).IsConcerned(new ApiEvent { Type="task.unread.updated",UserNum=userNum },apiScreenScopeOne);
			}
			Assert.IsTrue(OfUser(true,apiScreenScope,5));
			Assert.IsFalse(OfUser(true,apiScreenScope,6));
			Assert.IsTrue(OfUser(true,apiScreenScope,null));
			Assert.IsTrue(OfUser(true,_apiScreenScopeAll,6),"Who asks is not known.");
			//Where the answer has UserNums, a null in it is any user and never the caller alone.
			Assert.IsTrue(OfUser(false,apiScreenScope.WithAnswer(null,null,null),6));
			Assert.IsFalse(OfUser(false,apiScreenScope.WithAnswer(null,null,new long[] { 5 }),6));
		}

		///<summary>By: EmailAddressNum. An empty list in the event is none of the user's mailboxes; null is any.</summary>
		[TestMethod]
		public void AnEventOfAnEmail_IsComparedWithTheMailboxesAskedFor() {
			ApiChangedBy apiChangedBy=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.EmailAddressNum,"emailmessage.*") });
			ApiScreenScope apiScreenScope=new ApiScreenScope().WithRequest(emailAddressNums:new long[] { 3 });
			bool Is(ApiScreenScope apiScreenScopeOne,params long[]? emailAddressNums) {
				return apiChangedBy.IsConcerned(new ApiEvent { Type="emailmessage.created",EmailAddressNums=emailAddressNums },apiScreenScopeOne);
			}
			Assert.IsTrue(Is(apiScreenScope,2,3));
			Assert.IsFalse(Is(apiScreenScope,2));
			Assert.IsFalse(Is(apiScreenScope,new long[0]));
			Assert.IsTrue(Is(apiScreenScope,null));
			Assert.IsTrue(Is(_apiScreenScopeAll,2));
			Assert.IsFalse(Is(_apiScreenScopeAll,new long[0]));
			Assert.IsFalse(Is(apiScreenScope.WithAnswer(new long[] { 7 },null,null),2));
		}

		///<summary>With: the events' keys are enough, unless another entry needs the whole.</summary>
		[TestMethod]
		public void AnEntryWithWith_NeedsOnlyTheEventsKeys() {
			ApiChangedBy apiChangedBy=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.Day,"appointment.*") { With="AptNums" },new ApiChangedByEvents(ApiChangedByMember.PatNum,"appointment.*","patient.*"),
				new ApiChangedByEvents(ApiChangedByMember.All,"operatory.*") { With="OperatoryNums" },new ApiChangedByEvents(ApiChangedByMember.All,"operatory.deleted") { With="AptNums" } });
			ApiScreenScope apiScreenScope=new ApiScreenScope(new long[] { 7 },new DateTime(2026,12,10));
			string Get(ApiEvent apiEvent) {
				return apiChangedBy.IsKeyEnough(apiEvent,apiScreenScope,out string parameter) ? parameter : "no"+parameter;
			}
			DateTime[] arrayDays={ new DateTime(2026,12,10) };
			Assert.AreEqual("AptNums",Get(new ApiEvent { Type="appointment.updated",Key=1,PatNum=8,Days=arrayDays }));
			Assert.AreEqual("no",Get(new ApiEvent { Type="appointment.updated",Key=1,PatNum=7,Days=arrayDays }),"The patient's entry needs the whole.");
			Assert.AreEqual("no",Get(new ApiEvent { Type="appointment.updated",PatNum=8,Days=arrayDays }),"Without a key.");
			Assert.AreEqual("no",Get(new ApiEvent { Type="appointment.updated",Key=1,PatNum=8,Days=new[] { new DateTime(2026,12,11) } }),"Of no concern.");
			Assert.AreEqual("OperatoryNums",Get(new ApiEvent { Type="operatory.updated",Key=1 }));
			Assert.AreEqual("no",Get(new ApiEvent { Type="operatory.deleted",Key=1 }),"Two parameters.");
			Assert.AreEqual("no",Get(new ApiEvent { Type=ApiChangedBy.TypeChangesUnknown,Key=1,Types=new[] { "operatory.updated" } }));
			Assert.IsTrue(apiChangedBy.IsConcerned(new ApiEvent { Type="appointment.updated",Key=1,PatNum=8,Days=arrayDays },apiScreenScope),"It concerns the screen like any other.");
		}

		///<summary>The patient dashboard, whose layout decides which parts there are: a payment is nothing to a tooth chart alone.</summary>
		[TestMethod]
		public void AnEventOfAPartOfTheAnswer_ConcernsTheScreenThatHasThePart() {
			ApiChangedBy apiChangedBy=ApiOperations.GetPatientDashboard.ChangedBy!;
			Assert.IsTrue(apiChangedBy.ListEvents.Any(x => x.WhenParts!=null && x.WhenParts.Contains("Pictures")));
			Assert.IsFalse(apiChangedBy.ListEvents.Any(x => x.By==ApiChangedByMember.Unknown));
			Assert.IsTrue(apiChangedBy.ListEvents.Where(x => x.WhenParts!=null).All(x => x.When==null),"A part is no parameter.");
			ApiScreenScope apiScreenScope=new ApiScreenScope(new long[] { 7 }).WithRequest(new[] { "SheetDefNum","ClinicNum" });
			bool Is(string type,params string[] parts) => apiChangedBy.IsConcerned(new ApiEvent { Type=type,PatNum=7 },apiScreenScope.WithParts(parts));
			Assert.IsFalse(Is("claimproc.updated","ToothChart"));
			Assert.IsTrue(Is("claimproc.updated","ToothChart","Coverages"));
			Assert.IsTrue(Is("toothinitial.created","ToothChart"));
			Assert.IsTrue(Is("patient.updated"),"The patient's own always.");
			Assert.IsTrue(apiChangedBy.IsConcerned(new ApiEvent { Type="claimproc.updated",PatNum=7 },apiScreenScope),"Before the first answer.");
		}

		///<summary>What this program does not know of the specification costs calls, never an old screen.</summary>
		[TestMethod]
		public void AnUnknownKeyword_ConcernsEverything() {
			ApiScreenScope apiScreenScope=new ApiScreenScope(new long[] { 7 }).WithRequest(new string[0],x => false,1,1);
			ApiEvent apiEvent=new ApiEvent { Type="patient.updated",PatNum=8,Key=8 };
			ApiChangedBy apiChangedByEntry=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.Unknown,"patient.*") { When=new[] { "Kind" },With="PatNums" } });
			Assert.IsTrue(apiChangedByEntry.IsConcerned(apiEvent,apiScreenScope));
			Assert.IsFalse(apiChangedByEntry.IsKeyEnough(apiEvent,apiScreenScope,out _));
			Assert.IsFalse(apiChangedByEntry.IsConcerned(new ApiEvent { Type="claim.updated",PatNum=8 },apiScreenScope),"The types are known.");
			ApiChangedBy apiChangedByWhole=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"claim.*") { With="ClaimNums" } },isUnknown:true);
			Assert.IsTrue(apiChangedByWhole.IsConcerned(apiEvent,apiScreenScope));
			Assert.IsFalse(apiChangedByWhole.IsKeyEnough(new ApiEvent { Type="claim.updated",PatNum=7,Key=1 },apiScreenScope,out _));
			Assert.IsFalse(new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"claim.*") }).IsConcerned(apiEvent,apiScreenScope));
		}

		///<summary>Fails when the specification got a keyword that nobody has built in yet: such an operation would be asked for far too often.</summary>
		[TestMethod]
		public void NoOperationOfThisBuild_HasAnUnknownKeyword() {
			ApiOperation[] arrayOperations=ApiOperations.All.Where(x => x.ChangedBy!=null).ToArray();
			Assert.IsTrue(arrayOperations.Length>0);
			CollectionAssert.AreEqual(new string[0],arrayOperations.Where(x => x.ChangedBy!.IsUnknown || x.ChangedBy.ListEvents.Any(y => y.By==ApiChangedByMember.Unknown)).Select(x => x.OperationId).ToArray());
		}

		[TestMethod]
		public void ChangesUnknown_ConcernsWhatItNamesOrEverything() {
			ApiChangedBy apiChangedBy=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"patient.updated"),new ApiChangedByEvents(ApiChangedByMember.All,"claim.*") });
			bool Is(ApiChangedBy apiChangedByOne,params string[] types) {
				return apiChangedByOne.IsConcerned(new ApiEvent { Type=ApiChangedBy.TypeChangesUnknown,Types=types.Length==0 ? null : types },new ApiScreenScope(new long[0]));
			}
			Assert.IsTrue(Is(apiChangedBy));
			Assert.IsTrue(Is(new ApiChangedBy(new ApiChangedByEvents[0])));
			Assert.IsTrue(Is(apiChangedBy,"patient.*"));
			Assert.IsTrue(Is(apiChangedBy,"task.*","claim.updated"));
			Assert.IsFalse(Is(apiChangedBy,"task.*","patientnote.*"));
		}

		[TestMethod]
		public void AnEventThatStandsForOneTheUserMayNotSeeIsOneMoreEntry() {
			//The code knows no such type: with another name it would be the same.
			ApiScreenScope apiScreenScope=new ApiScreenScope(new long[] { 7 });
			foreach(string type in new[] { "system.screens_changed","another.name" }) {
				ApiChangedBy apiChangedBy=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"claimproc.*"),new ApiChangedByEvents(ApiChangedByMember.PatNum,type) });
				Assert.IsTrue(apiChangedBy.IsConcerned(MakeEvent(1,type,7),apiScreenScope));
				Assert.IsFalse(apiChangedBy.IsConcerned(MakeEvent(1,type,8),apiScreenScope));
				Assert.IsTrue(apiChangedBy.IsConcerned(MakeEvent(1,type),apiScreenScope));
				Assert.IsFalse(new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"claimproc.*") }).IsConcerned(MakeEvent(1,type,7),apiScreenScope));
			}
			//A type may stand there twice with something else to compare; one that fits is enough.
			ApiChangedBy apiChangedByTwice=new ApiChangedBy(new[] { new ApiChangedByEvents(ApiChangedByMember.Day,"appointment.*"),new ApiChangedByEvents(ApiChangedByMember.PatNum,"appointment.*") });
			ApiScreenScope apiScreenScopeDay=new ApiScreenScope(new long[] { 7 },new DateTime(2026,12,10));
			Assert.IsTrue(apiChangedByTwice.IsConcerned(new ApiEvent { Type="appointment.updated",PatNum=7,Days=new[] { new DateTime(2026,12,1) } },apiScreenScopeDay));
			Assert.IsTrue(apiChangedByTwice.IsConcerned(new ApiEvent { Type="appointment.updated",PatNum=8,Days=new[] { new DateTime(2026,12,10) } },apiScreenScopeDay));
			Assert.IsFalse(apiChangedByTwice.IsConcerned(new ApiEvent { Type="appointment.updated",PatNum=8,Days=new[] { new DateTime(2026,12,1) } },apiScreenScopeDay));
			Assert.ThrowsExactly<ArgumentException>(() => new ApiChangedByEvents(ApiChangedByMember.All,"Patient"));
			Assert.ThrowsExactly<ArgumentException>(() => new ApiChangedByEvents(ApiChangedByMember.All));
		}
		#endregion

		#region The events that are kept
		private static ApiAsOf? GetMust(ApiEventHistory apiEventHistory,long shows,params long[] numsConcerned) {
			return apiEventHistory.GetMustHave(new ApiAsOf("s1",shows),x => numsConcerned.Contains(x.EventNum));
		}

		[TestMethod]
		public void History_KnowsWhatAScreenMisses() {
			ApiEventHistory apiEventHistory=new ApiEventHistory();
			Assert.IsTrue(apiEventHistory.Add(MakeEvent(9),out _));
			Assert.IsNull(GetMust(apiEventHistory,1,9),"Before the first \"up to N\" nothing can be said.");
			Assert.IsTrue(apiEventHistory.NotePosition(UpTo(10),out bool isSeriesNew));
			Assert.IsFalse(isSeriesNew);
			Assert.IsTrue(apiEventHistory.Add(MakeEvent(12),out _));
			Assert.IsTrue(apiEventHistory.Add(MakeEvent(14),out _));
			Assert.IsTrue(apiEventHistory.Add(MakeEvent(13),out _),"Out of order.");
			Assert.IsFalse(apiEventHistory.Add(MakeEvent(12),out _),"Twice.");
			Assert.IsFalse(apiEventHistory.NotePosition(UpTo(14),out _));
			Assert.AreEqual(3,apiEventHistory.Count);
			Assert.IsNull(GetMust(apiEventHistory,10));
			Assert.AreEqual(new ApiAsOf("s1",13),GetMust(apiEventHistory,10,12,13));
			Assert.AreEqual(new ApiAsOf("s1",13),GetMust(apiEventHistory,12,12,13));
			Assert.IsNull(GetMust(apiEventHistory,13,12,13));
			Assert.AreEqual(new ApiAsOf("s1",10),GetMust(apiEventHistory,9),"What was before the stream is not known.");
			Assert.AreEqual(new ApiAsOf("s1",14),GetMust(apiEventHistory,9,14));
			Assert.IsNull(apiEventHistory.GetMustHave(new ApiAsOf("s2",1),x => true),"Another series can't be compared.");
			Assert.AreEqual(14L,apiEventHistory.NumNewest);
		}

		[TestMethod]
		public void History_TwoEventsOfOneNumberAreBothKept() {
			ApiEventHistory apiEventHistory=new ApiEventHistory();
			apiEventHistory.NotePosition(UpTo(10),out _);
			Assert.IsTrue(apiEventHistory.Add(MakeEvent(12,"system.screens_changed",7),out _));
			Assert.IsTrue(apiEventHistory.Add(MakeEvent(12,"system.screens_changed",8),out _));
			Assert.IsTrue(apiEventHistory.Add(MakeEvent(12,"claimproc.updated",7),out _));
			Assert.IsTrue(apiEventHistory.Add(MakeEvent(13),out _));
			Assert.IsFalse(apiEventHistory.Add(MakeEvent(12,"system.screens_changed",7),out _));
			Assert.IsFalse(apiEventHistory.Add(MakeEvent(12,"claimproc.updated",7),out _));
			Assert.AreEqual(4,apiEventHistory.Count);
			Assert.AreEqual(new ApiAsOf("s1",12),apiEventHistory.GetMustHave(new ApiAsOf("s1",10),x => x.PatNum==8));
		}

		[TestMethod]
		public void History_DropsWhatNobodyNeeds() {
			ApiEventHistory apiEventHistory=new ApiEventHistory();
			apiEventHistory.NotePosition(UpTo(10),out _);
			for(long num=11;num<=20;num++) {
				apiEventHistory.Add(MakeEvent(num),out _);
			}
			apiEventHistory.Trim(15);
			Assert.AreEqual(5,apiEventHistory.Count);
			Assert.IsNull(GetMust(apiEventHistory,15));
			Assert.AreEqual(new ApiAsOf("s1",15),GetMust(apiEventHistory,14));
			apiEventHistory.Trim(12);
			Assert.AreEqual(5,apiEventHistory.Count);
			Assert.IsTrue(apiEventHistory.Add(MakeEvent(13),out _),"Too late to be kept; the screens still hear of it.");
			Assert.AreEqual(5,apiEventHistory.Count);
			apiEventHistory.Trim(99);
			Assert.AreEqual(0,apiEventHistory.Count);
			Assert.IsNull(GetMust(apiEventHistory,20));
		}

		[TestMethod]
		public void History_IsBoundedAndSaysWhenItDropped() {
			ApiEventHistory apiEventHistory=new ApiEventHistory();
			apiEventHistory.NotePosition(UpTo(0),out _);
			int countGaps=0;
			for(long num=1;num<=10*ApiEventHistory.MaxEvents;num++) {
				apiEventHistory.Add(MakeEvent(num),out bool isGapNew);
				countGaps+=isGapNew ? 1 : 0;
				Assert.IsLessThanOrEqualTo(ApiEventHistory.MaxEvents,apiEventHistory.Count);
			}
			Assert.IsInRange(15,20,countGaps);
			Assert.IsNotNull(GetMust(apiEventHistory,0),"The screen that shows 0 has to ask.");
			Assert.IsNull(GetMust(apiEventHistory,10*ApiEventHistory.MaxEvents-1));
		}

		[TestMethod]
		public void History_AnotherSeriesBeginsAnew() {
			ApiEventHistory apiEventHistory=new ApiEventHistory();
			apiEventHistory.NotePosition(UpTo(100),out _);
			apiEventHistory.Add(MakeEvent(101),out _);
			Assert.IsTrue(apiEventHistory.NotePosition(UpTo(5,"s2"),out bool isSeriesNew));
			Assert.IsTrue(isSeriesNew);
			Assert.AreEqual("s2",apiEventHistory.Series);
			Assert.AreEqual(0,apiEventHistory.Count);
			Assert.AreEqual(5L,apiEventHistory.NumNewest);
			apiEventHistory.Clear();
			Assert.AreEqual(0L,apiEventHistory.NumNewest);
			Assert.IsTrue(apiEventHistory.NotePosition(UpTo(7,"s2"),out isSeriesNew));
			Assert.IsFalse(isSeriesNew);
		}
		#endregion

		#region The stream
		private sealed class Follower:IApiEventFollower {
			private readonly List<string> _listHeard=new List<string>();
			public ApiAsOf? Shows { get; set; }
			public ApiAsOf? MustHave { get; set; }

			public void Hear(ApiEventNews apiEventNews) {
				lock(_listHeard) {
					_listHeard.Add(apiEventNews.Kind+(apiEventNews.Event==null ? "" : apiEventNews.Event.EventNum.ToString())+(apiEventNews.Kind==ApiEventNewsKind.SeriesNew ? apiEventNews.Series : ""));
				}
			}

			public string GetHeard() {
				lock(_listHeard) {
					return string.Join(" ",_listHeard);
				}
			}

			public int Count(string text) {
				lock(_listHeard) {
					return _listHeard.Count(x => x==text);
				}
			}
		}

		private sealed class Rig:IDisposable {
			public readonly FollowedEventsApi Api;
			public readonly ApiEventStream Stream;
			public readonly Follower Follower=new Follower();
			public readonly List<string> ListLog=new List<string>();
			public volatile bool IsActive=true;
			private readonly TimersClock _clock;

			public Rig(TimersClock clock,bool isPosition=true,bool isStarted=true) {
				_clock=clock;
				Api=new FollowedEventsApi(clock) { Num=100 };
				Stream=new ApiEventStream(Api.OpenAsync,clock,isPosition,x => { lock(ListLog) { ListLog.Add(x); } });
				Stream.Follow(Follower);
				if(isStarted) {
					Start();
				}
			}

			public void Start() {
				Stream.Start(() => IsActive);
				WaitUntil(() => Follower.Count("Gap")==1 || Follower.Count("Connected")==1 && Api.GetOpened()[0].Request.IsPosition==false,"open");
			}

			///<summary>Lets time pass, with "up to N" every 5 seconds where the API is there.</summary>
			public void Pass(int seconds,bool isSigns=true) {
				for(int i=0;i<seconds;i++) {
					_clock.Advance(TimeSpan.FromSeconds(1));
					if(isSigns && i%5==4) {
						int count=Follower.Count("Position");
						Api.SendPosition();
						WaitUntil(() => Follower.Count("Position")==count+1,"up to N");
					}
				}
			}

			public void WaitForOpen(int count) {
				WaitUntil(() => Api.GetOpened().Count>=count,"connection "+count);
				Assert.HasCount(count,Api.GetOpened());
			}

			public void Dispose() {
				Stream.Dispose();
			}
		}

		[TestMethod]
		public void Stream_AsksForEverythingAndGoesOnFromUpToN() {
			using Rig rig=new Rig(_clock,isStarted:false);
			using ApiEventSubscription apiEventSubscription=rig.Stream.Subscribe("task.*",x => { });
			rig.Start();
			ApiEventStreamRequest apiEventStreamRequest=rig.Api.GetOpened().Single().Request;
			Assert.IsTrue(apiEventStreamRequest.IsPosition);
			Assert.AreEqual("",apiEventStreamRequest.Types,"One stream for everything, whoever subscribes.");
			Assert.AreEqual("",apiEventStreamRequest.LastEventId);
			Assert.AreEqual("",apiEventStreamRequest.Series);
			//103 comes before 102 and then the connection breaks: 102 is not lost, because the stream goes on from "up to 101".
			rig.Api.Change("task.updated");
			rig.Pass(5);
			rig.Api.Change("task.updated",isSent:false);
			rig.Api.Change("task.updated");
			WaitUntil(() => rig.Follower.Count("Event103")==1,"103");
			rig.Api.End(isError:true);
			rig.WaitForOpen(2);
			Assert.AreEqual("101",rig.Api.GetOpened()[1].Request.LastEventId);
			Assert.AreEqual("s1",rig.Api.GetOpened()[1].Request.Series);
			Assert.IsTrue(rig.Api.GetOpened()[1].Request.IsBackground);
			WaitUntil(() => rig.Follower.Count("Event102")==1,"102");
			WaitUntil(() => rig.Follower.Count("Connected")==2,"connected");
			Assert.AreEqual(1,rig.Follower.Count("Event103"),"Sent again, heard once.");
			Assert.AreEqual(0,rig.Follower.Count("Lost"));
			Assert.AreEqual(1,rig.Follower.Count("Gap"));
		}

		[TestMethod]
		public void Stream_SubscribersGetEachEventOnce() {
			using Rig rig=new Rig(_clock);
			List<long> listNums=new List<long>();
			int countRereads=0;
			using ApiEventSubscription apiEventSubscription=rig.Stream.Subscribe("task.*",x => { lock(listNums) { listNums.AddRange(x.Select(y => y.EventNum)); } },() => Interlocked.Increment(ref countRereads));
			rig.Api.Change("task.updated");
			rig.Api.Change("patient.updated");
			rig.Api.Change("task.created");
			rig.Api.SendAgain(101);
			rig.Api.Change("task.deleted");
			WaitUntil(() => { lock(listNums) { return listNums.Count>=3; } },"three");
			CollectionAssert.AreEqual(new long[] { 101,103,104 },listNums);
			rig.Api.Change(ApiChangedBy.TypeChangesUnknown,types:new[] { "patient.*" });
			rig.Api.Change(ApiChangedBy.TypeChangesUnknown,types:new[] { "task.updated" });
			WaitUntil(() => rig.Follower.Count("Event106")==1 && Volatile.Read(ref countRereads)==1,"reads again");
			rig.Api.Change(ApiChangedBy.TypeChangesUnknown);
			WaitUntil(() => Volatile.Read(ref countRereads)==2,"reads again, whatever it is");
		}

		[TestMethod]
		public void Stream_NoticesACutAfterThreeSignsMissed() {
			using Rig rig=new Rig(_clock);
			rig.Pass(60);
			Assert.HasCount(1,rig.Api.GetOpened());
			rig.Pass(14,isSigns:false);
			rig.Api.Send(": keepalive\n\n");
			rig.Api.Change("task.updated");//other lines are no sign of life: only "up to N" says that nothing is missing
			WaitUntil(() => rig.Follower.Count("Event101")==1,"101");
			Assert.HasCount(1,rig.Api.GetOpened());
			Assert.IsTrue(rig.Stream.IsConnected);
			rig.Pass(1,isSigns:false);
			rig.WaitForOpen(2);
			StringAssert.Contains(string.Join("\n",rig.ListLog),"no sign of life");
		}

		[TestMethod]
		public void Stream_ThatNeverSaysUpToNIsNoneToRelyOn() {
			using Rig rig=new Rig(_clock);
			rig.Api.IsWithoutPosition=true;
			rig.Api.End(isError:true);
			rig.WaitForOpen(2);
			WaitUntil(() => rig.Follower.Count("Connected")==2,"connected");
			for(int i=0;i<14;i++) {
				rig.Api.Send(": keepalive\n\n");
				rig.Pass(1,isSigns:false);
			}
			Assert.IsTrue(rig.Stream.IsConnected);
			rig.Pass(1,isSigns:false);
			WaitUntil(() => !rig.Stream.IsConnected,"noticed");
			Thread.Sleep(50);
			rig.Pass(1,isSigns:false);//a connection that has not shown to be good: the next attempt waits a second
			rig.WaitForOpen(3);
		}

		[TestMethod]
		public void Stream_IsOpenBeforeTheFirstScreen() {
			FollowedEventsApi followedEventsApi=new FollowedEventsApi(_clock);
			using ApiEventStream apiEventStream=new ApiEventStream(followedEventsApi.OpenAsync,_clock,isPosition:true,x => { });
			apiEventStream.Start(() => true);
			WaitUntil(() => apiEventStream.IsConnected,"connected");
		}

		[TestMethod]
		public void Stream_TellsTheScreensWhenItHadToDropEvents() {
			using Rig rig=new Rig(_clock);
			rig.Follower.Shows=new ApiAsOf("s1",100);
			for(int i=0;i<=ApiEventHistory.MaxEvents;i++) {
				rig.Api.Change("claim.updated");
			}
			WaitUntil(() => rig.Follower.Count("Gap")==2,"told");
			Assert.IsNotNull(rig.Stream.History.GetMustHave(rig.Follower.Shows.Value,x => false));
			Assert.AreEqual(1,rig.Follower.Count("Event1100"));
		}

		[TestMethod]
		public void Stream_TriesAtOnceThenEachSecond() {
			using Rig rig=new Rig(_clock);
			rig.Pass(10);
			int countAttempts=0;
			rig.Stream.StateChanged+=(state,why) => Interlocked.Increment(ref countAttempts);
			rig.Api.IsAway=true;
			rig.Api.End(isError:false);
			WaitUntil(() => rig.Stream.State==ApiEventStreamState.NotConnected && rig.Stream.Why.Contains("dropped"),"tried at once");
			rig.Pass(59,isSigns:false);
			rig.Api.IsAway=false;
			Thread.Sleep(50);
			rig.Pass(1,isSigns:false);
			rig.WaitForOpen(2);
			Assert.AreEqual(1.0,ApiEventStream.GetWaitAfterCut(TimeSpan.FromSeconds(119)).TotalSeconds);
			Assert.AreEqual(5.0,ApiEventStream.GetWaitAfterCut(TimeSpan.FromSeconds(120)).TotalSeconds);
			Assert.AreEqual(30.0,ApiEventStream.GetWaitAfterCut(TimeSpan.FromMinutes(10)).TotalSeconds);
		}

		[TestMethod]
		public void Stream_AnApiThatEndsEveryConnectionIsNotHammered() {
			using Rig rig=new Rig(_clock);
			rig.Api.End(isError:false);
			rig.WaitForOpen(2);//at once
			for(int count=2;count<6;count++) {
				WaitUntil(() => rig.Follower.Count("Connected")==count,"connected "+count);
				rig.Api.End(isError:false);
				WaitUntil(() => !rig.Stream.IsConnected,"ended");
				Thread.Sleep(30);
				rig.WaitForOpen(count);
				_clock.Advance(TimeSpan.FromSeconds(1));
				rig.WaitForOpen(count+1);
			}
		}

		[TestMethod]
		public void Stream_ThatStaysBehindCountsAsCut() {
			using Rig rig=new Rig(_clock);
			rig.Follower.Shows=new ApiAsOf("s1",100);
			//The API answered a save with 105 and the stream says no more than 100.
			rig.Follower.MustHave=new ApiAsOf("s1",105);
			for(int i=0;i<3;i++) {
				rig.Pass(5);
			}
			Assert.HasCount(1,rig.Api.GetOpened());
			_clock.Advance(TimeSpan.FromSeconds(10));//not to the second: the stream notes when it began to wait after it has told of the position, so a moment later than this test may think
			rig.Api.SendPosition();
			rig.WaitForOpen(2);
			StringAssert.Contains(string.Join("\n",rig.ListLog),"stays behind: up to 100, and 105 is known");
		}

		[TestMethod]
		public void Stream_ThatMovesIsNotBehind() {
			using Rig rig=new Rig(_clock);
			//There is always a number that it has not reached, but never the same for long.
			for(int i=0;i<20;i++) {
				rig.Api.Num+=10;
				rig.Follower.MustHave=new ApiAsOf("s1",rig.Api.Num+3);
				rig.Pass(5);
			}
			//A number of another series says nothing.
			rig.Follower.MustHave=new ApiAsOf("s0",999999);
			rig.Pass(60);
			Assert.HasCount(1,rig.Api.GetOpened());
		}

		[TestMethod]
		public void Stream_ResetInTheMiddle() {
			using Rig rig=new Rig(_clock);
			rig.Pass(5);
			rig.Api.SendReset();
			WaitUntil(() => rig.Follower.Count("Lost")==1,"lost");
			Assert.AreEqual(1,rig.Follower.Count("Gap"));
			rig.Api.Restore("s1",40);
			rig.Api.SendPosition();
			WaitUntil(() => rig.Follower.Count("Gap")==2,"counts anew");
			rig.Api.End(isError:true);
			rig.WaitForOpen(2);
			Assert.AreEqual("40",rig.Api.GetOpened()[1].Request.LastEventId,"The numbers went back.");
		}

		[TestMethod]
		public void Stream_WithoutANumberToGoOnFromCountsAsLost() {
			using Rig rig=new Rig(_clock);
			rig.Api.SendReset();
			WaitUntil(() => rig.Follower.Count("Lost")==1,"lost");
			rig.Api.End(isError:true);
			rig.WaitForOpen(2);
			Assert.AreEqual("",rig.Api.GetOpened()[1].Request.LastEventId);
			WaitUntil(() => rig.Follower.Count("Lost")==2,"what came between was not sent");
		}

		[TestMethod]
		public void Stream_AnotherSeries() {
			using Rig rig=new Rig(_clock);
			int countRereads=0;
			using ApiEventSubscription apiEventSubscription=rig.Stream.Subscribe("task.*",x => { },() => Interlocked.Increment(ref countRereads));
			rig.Api.Restore("s2",30);
			rig.Api.SendPosition();
			WaitUntil(() => rig.Follower.Count("SeriesNews2")==1 && rig.Follower.Count("Gap")==2,"the new series");
			WaitUntil(() => Volatile.Read(ref countRereads)==1,"read again");
			Assert.AreEqual("s2",rig.Stream.History.Series);
			//After a cut: the API sees by the series that the number is not one of its own.
			rig.Api.Restore("s3",20);
			rig.Api.End(isError:true);
			rig.WaitForOpen(2);
			Assert.AreEqual("30",rig.Api.GetOpened()[1].Request.LastEventId);
			Assert.AreEqual("s2",rig.Api.GetOpened()[1].Request.Series);
			WaitUntil(() => rig.Follower.Count("Lost")==1 && rig.Follower.Count("SeriesNews3")==1,"reset and the new series");
		}

		[TestMethod]
		public void Stream_KeepsNoMoreThanTheScreensNeed() {
			using Rig rig=new Rig(_clock);
			Follower followerNew=new Follower();//nothing shown yet
			rig.Stream.Follow(followerNew);
			for(int i=0;i<10;i++) {
				rig.Api.Change("task.updated");
			}
			rig.Follower.Shows=new ApiAsOf("s1",104);
			rig.Pass(5);
			WaitUntil(() => rig.Stream.History.Count==6,"105 to 110");
			rig.Follower.Shows=new ApiAsOf("s1",110);
			rig.Pass(5);
			WaitUntil(() => rig.Stream.History.Count==0,"none");
			rig.Stream.Unfollow(followerNew);
			rig.Pass(5);
			Assert.AreEqual(2,followerNew.Count("Position"));
		}

		[TestMethod]
		public void Stream_OpensAtOnceWhenTheComputerWakes() {
			using Rig rig=new Rig(_clock);
			rig.Pass(5);
			rig.Stream.ComputerWoke();//connected, as far as anybody knows
			rig.WaitForOpen(2);
			Assert.AreEqual("100",rig.Api.GetOpened()[1].Request.LastEventId);
			WaitUntil(() => rig.Stream.IsConnected,"connected");
			//Waiting for the next attempt.
			rig.Api.IsAway=true;
			rig.Api.End(isError:true);
			WaitUntil(() => rig.Stream.Why.Contains("dropped"),"away");
			Thread.Sleep(50);
			rig.Api.IsAway=false;
			rig.Stream.ComputerWoke();
			rig.WaitForOpen(3);
		}

		[TestMethod]
		public void Stream_ClosesWhileNobodyIsThereAndTellsTheScreensFirst() {
			using Rig rig=new Rig(_clock);
			rig.Pass(5);
			rig.IsActive=false;
			_clock.Advance(TimeSpan.FromSeconds(5));
			WaitUntil(() => rig.Stream.Why==ApiEventStream.WhyInactive,"closed");
			Assert.IsFalse(rig.Stream.IsUserActive);
			_clock.Advance(TimeSpan.FromHours(1));
			Thread.Sleep(30);
			Assert.HasCount(1,rig.Api.GetOpened());
			rig.IsActive=true;
			rig.Stream.NoteInput();
			rig.WaitForOpen(2);
			WaitUntil(() => rig.Follower.Count("Connected")==2,"connected");
			StringAssert.Contains(rig.Follower.GetHeard(),"UserBack Connected");
			Assert.IsFalse(rig.Api.GetOpened()[1].Request.IsBackground,"The user opened it.");
			rig.Stream.NoteInput();
			rig.Pass(5);
			Assert.HasCount(2,rig.Api.GetOpened());
		}

		[TestMethod]
		public void Stream_KnowsTheTimeOfTheApi() {
			using Rig rig=new Rig(_clock);
			WaitUntil(() => rig.Stream.GetNow()==_clock.GetUtcNow(),"the same");
			rig.Api.Send("id: 100\nevent: position\ndata: {\"Series\":\"s1\",\"EventNum\":100,\"ServerDateTime\":\"2026-12-11T00:00:00Z\"}\n\n");
			WaitUntil(() => rig.Stream.GetNow()==new DateTimeOffset(2026,12,11,0,0,0,TimeSpan.Zero),"the API's");
			_clock.Advance(TimeSpan.FromSeconds(3));
			Assert.AreEqual(new DateTimeOffset(2026,12,11,0,0,3,TimeSpan.Zero),rig.Stream.GetNow());
		}

		[TestMethod]
		public void Stream_OfAnApiWithoutUpToNWorksAsBefore() {
			using Rig rig=new Rig(_clock,isPosition:false,isStarted:false);
			List<long> listNums=new List<long>();
			using ApiEventSubscription apiEventSubscription=rig.Stream.Subscribe("task.*",x => { lock(listNums) { listNums.AddRange(x.Select(y => y.EventNum)); } });
			rig.Start();
			ApiEventStreamRequest apiEventStreamRequest=rig.Api.GetOpened().Single().Request;
			Assert.AreEqual("task.*",apiEventStreamRequest.Types);
			Assert.IsFalse(apiEventStreamRequest.IsPosition);
			rig.Api.Change("task.updated");
			WaitUntil(() => { lock(listNums) { return listNums.Count==1; } },"101");
			_clock.Advance(TimeSpan.FromSeconds(44));
			Assert.HasCount(1,rig.Api.GetOpened());
			rig.Api.End(isError:true);
			WaitUntil(() => !rig.Stream.IsConnected,"ended");
			Thread.Sleep(30);
			Assert.HasCount(1,rig.Api.GetOpened());
			_clock.Advance(TimeSpan.FromSeconds(1));
			rig.WaitForOpen(2);
			Assert.AreEqual("101",rig.Api.GetOpened()[1].Request.LastEventId);
			Assert.AreEqual("",rig.Api.GetOpened()[1].Request.Series);
			Assert.AreEqual(0,rig.Follower.Count("Lost"));
		}

		[TestMethod]
		public void PositionIsAskedForOnlyWhereTheApiHasIt() {
			SystemCapabilities Get(params string[] features) {
				return new SystemCapabilities { ApiVersion="1.0",Parts=new List<SystemPart> { new SystemPart { Name="system",Resources=new List<SystemPartResourcesItem> {
					new SystemPartResourcesItem { Path="/events",Since="1.0",Operations=new List<string> { "streamEvents" },Features=features.ToList() } } } } };
			}
			Assert.IsTrue(ApiEventStream.IsPositionServed(Get("Position")));
			Assert.IsFalse(ApiEventStream.IsPositionServed(Get()));
			Assert.IsTrue(ApiEventStream.IsServed(Get()));
			Assert.IsFalse(ApiEventStream.IsPositionServed(null));
		}
		#endregion
	}
}
