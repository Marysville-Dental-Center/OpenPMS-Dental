// READS-CLINICAL, section 8 (docs/port-notes/READS-CLINICAL.md): the note that a dictation goes into, found and opened again through the OpenPMS API: by the service's word on each group note, as by the program's own
// rules (DictationRecords). Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Speech;
using Procedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsApi.Tests {
	public partial class DictationNoteWindowTests {
		///<summary>READS-CLINICAL, section 8: which note a dictation goes into, and how one opens again, by the service's word on each group note: the same as by the program's own rules, in one question.</summary>
		[TestMethod]
		public void ThroughTheApi_TheDaysNote_AndHowANoteOpens_AreOneQuestionEach() {
			Run(() => {
				Userod userodAdmin=Security.CurUser;
				Procedure procedureToday=NewGroupNote("Patient seen.");
				long patNum=procedureToday.PatNum;
				long procNumFilling=ProcGroupItems.GetForGroup(procedureToday.ProcNum).Single().ProcNum;
				Procedure procedureLocked=NewProcedure(patNum,_codeNumGroup,ProcStat.EC,"","Locked.",isLocked:true,daysAgo:1);
				List<Procedure> listNotes=new List<Procedure> { procedureToday,procedureLocked,NewProcedure(patNum,_codeNumGroup,ProcStat.EC,"","One of two.",daysAgo:2),
					NewProcedure(patNum,_codeNumGroup,ProcStat.EC,"","The other.",daysAgo:2) };
				DictationTarget[] arrayTargets=new[] { new DictationTarget(DictationPlaceKind.GroupNote,patNum,procedureToday.ProcNum),new DictationTarget(DictationPlaceKind.GroupNote,patNum,procedureLocked.ProcNum),
					new DictationTarget(DictationPlaceKind.AppendNote,patNum,procedureToday.ProcNum),new DictationTarget(DictationPlaceKind.ProcedureNote,patNum,procNumFilling),
					new DictationTarget(DictationPlaceKind.GroupNote,patNum+1,procedureToday.ProcNum),new DictationTarget(DictationPlaceKind.GroupNote,patNum,0) };
				DictationRecords dictationRecords=new DictationRecords();
				string GetDays() => string.Join(",",Enumerable.Range(0,4).Select(x => dictationRecords.GetVisitNoteOf(patNum,DateTime.Today.AddDays(-x))?.ProcNum??0));
				string GetPlaces() => string.Join(",",arrayTargets.Select(x => dictationRecords.GetOpenAs(x)));
				string days=GetDays();
				string places=GetPlaces();
				Assert.AreEqual(procedureToday.ProcNum+","+procedureLocked.ProcNum+",0,0",days);
				Assert.AreEqual("GroupNote,AppendNote,GroupNote,ChartAndCopyText,ChartAndCopyText,ChartAndCopyText",places);
				Dictionary<long,ProcNoteEditCheck> dictChecks=listNotes.ToDictionary(x => x.ProcNum,x => ProcNoteEditing.CanEdit(ProcNoteEditing.LoadProcedure(x.ProcNum)!,isAuditMode:false));
				using AreaKit areaKit=new AreaKit(ApiArea.Procedures);
				Security.CurUser=userodAdmin;
				bool isMayAppendServed=true;
				areaKit.Api.Serve(ApiOperations.ListProcedureGroupNotes,call => new JsonObject { ["Items"]=new JsonArray(listNotes.Where(x => x.PatNum.ToString()==call.Query["PatNum"]
					&& (!call.Query.ContainsKey("ProcDateFrom") || (x.ProcDate.ToString("yyyy-MM-dd")==call.Query["ProcDateFrom"] && call.Query["ProcDateFrom"]==call.Query["ProcDateTo"]))).Select(x => {
						JsonObject jsonObject=new JsonObject { ["ProcNum"]=x.ProcNum,["PatNum"]=x.PatNum,["ProcNums"]=new JsonArray(),["Note"]=x.Note,["IsSigned"]=false,["MayChange"]=dictChecks[x.ProcNum].CanEdit };
						if(isMayAppendServed) {
							jsonObject["MayAppend"]=dictChecks[x.ProcNum].CanAppend;
						}
						return (JsonNode)jsonObject;
					}).ToArray()) });
				GroupNoteRights.IsServedInTest=true;
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Procedures;
				try {
					areaKit.TakeRequests();
					Assert.AreEqual(days,GetDays());
					Assert.AreEqual(4,areaKit.TakeRequests().Count,"One for each day.");
					Assert.AreEqual(places,GetPlaces());
					Assert.AreEqual(5,areaKit.TakeRequests().Count,"One for each place that has a number.");
					isMayAppendServed=false;
					Assert.ThrowsExactly<ApiException>(() => dictationRecords.GetVisitNote(patNum),"An answer without the right is none: nothing is guessed.");
				}
				finally {
					GroupNoteRights.IsServedInTest=false;
					ApiRouting.FuncIsReadRoutedOverride=null;
				}
			});
		}
	}
}
