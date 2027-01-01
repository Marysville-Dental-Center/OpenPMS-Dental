// CODES-SEVERAL (docs/specs/choose-several-codes.md): Add in Edit Appointment with several codes: those without a tooth or area in one save, then Edit Procedure for each of the others. The rig is that of
// AppointmentEditTests. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using Crud=OpenPmsDentalBusiness.Crud;
using Procedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsApi.Tests {
	public partial class AppointmentEditTests {
		private static ProcedureCode AddCode(string procCode,TreatmentArea treatmentArea) {
			if(ProcedureCodes.GetCodeNum(procCode)==0) {
				Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode=procCode,Descript="Sample "+procCode,AbbrDesc=procCode,TreatArea=treatmentArea,ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
				Cache.Refresh(InvalidType.ProcCodes);
			}
			return ProcedureCodes.GetProcCode(procCode).Copy();
		}

		///<summary>Chosen: a tooth, an exam, a quadrant, a cleaning. The exam and the cleaning go together; the two others are asked about, and Cancel leaves each of them out. When the fee for the first window can't be
		///read, no window opens; when the save gets no answer, neither. Both times the codes that were not entered are named.</summary>
		[TestMethod]
		public void Add_WithSeveralCodes_IsOneSaveForThoseWithoutATooth_AndAWindowForEachOther() {
			ScratchDb.Connect(_dbName);
			List<ProcedureCode> listCodes=new List<ProcedureCode> { AddCode("T7140",TreatmentArea.Tooth),AddCode("T0120",TreatmentArea.Mouth),AddCode("T4341",TreatmentArea.Quad),AddCode("T1110",TreatmentArea.None) };
			using Rig rig=new Rig(isApi:true);
			List<string> listDone=new List<string>();
			long procNum=9200;
			bool isAway=false;
			int countFeesAsked=0;
			rig.Kit!.Api.Serve(ApiOperations.LookupFee,call => {
				countFeesAsked++;
				throw new FakeSetupListsApi.Refusal(503,"unavailable","The database cannot be reached");
			});
			rig.Kit!.Api.Serve(ApiOperations.CreateProcedures,call => {
				if(isAway) {
					throw new FakeSetupListsApi.Refusal(503,"unavailable","The database cannot be reached");
				}
				listDone.Add("saved "+string.Join(",",call.Body["Entries"]!.AsArray().Select(x => ProcedureCodes.GetStringProcCode((long)x!["CodeNum"]!))));
				JsonArray jsonArray=new JsonArray();
				foreach(JsonNode? jsonNode in call.Body["Entries"]!.AsArray()) {
					JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Procedure>(),new Procedure { PatNum=_patient.PatNum,ProcStatus=ProcStat.TP,ProcDate=DateTime.Today,DateTP=DateTime.Today });
					foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonNode!.AsObject()) {
						jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
					}
					jsonObject["ProcNum"]=++procNum;
					jsonArray.Add((JsonNode)jsonObject);
				}
				return new JsonObject { ["Items"]=jsonArray };
			});
			List<string> listMessages=WindowRig.Run(() => {
				using FormApptEdit form=new FormApptEdit(_appointment.AptNum);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				WindowRig.Call(form,"FormApptEdit_Load");
				WaitUntil(() => IsFilled(form),"the window");
				Pump();
				WindowRig.CallThis(form,"AddWithoutWindow",new List<string> { "T0120" });
				Assert.AreEqual(1,WindowRig.Get<GridOD>(form,"gridProc").SelectedTags<Procedure>().Count(x => x.ProcNum>9200),"On the appointment.");
				listDone.Clear();
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments || x==ApiArea.Procedures;//as in a practice: the fee for a window comes from the API
				WindowRig.CallThis(form,"AddSeveral",listCodes);
				Assert.IsTrue(countFeesAsked>0,"The fee was asked for.");
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments;//the window itself is not what is tested here: it reads the database
				listDone.Add("with a fee");
				WindowRig.CallThis(form,"AddSeveral",listCodes);
				listDone.Add("no answer");
				isAway=true;
				WindowRig.CallThis(form,"AddSeveral",listCodes);
			},form => {
				if(form is FormProcEdit) {
					listDone.Add("window "+ProcedureCodes.GetStringProcCode(WindowRig.Get<Procedure>(form,"_procedure").CodeNum));
				}
				return false;//closed: Cancel
			});
			Assert.AreEqual("saved T0120,T1110; with a fee; saved T0120,T1110; window T7140; window T4341; no answer",string.Join("; ",listDone));
			Assert.AreEqual(2,listMessages.Count(x => x.Contains("These codes were not entered: T7140, T4341",StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}
	}
}
