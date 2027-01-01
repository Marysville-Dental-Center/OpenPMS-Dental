// MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, sections 4 and 6.3): the setup lists' records that are saved with their rows, each in one call: letter
// merges, pharmacies, automation, chart views and auto notes; and the two saves of several plain rows, the order of certifications and the billing
// overrides of insurance plans. The API writes the log lines and sends the signals.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class ApiSetupRecords {
		#region Letter merges
		///<summary>Saves the letter merge with the names of its fields, in their order. The names the window loaded are listNamesOld; letterMergeOld is null for
		///a new one, whose key is put into it.</summary>
		public static void SaveLetterMerge(LetterMerge letterMerge,LetterMerge? letterMergeOld,List<string> listNames,List<string> listNamesOld) {
			LetterMergeSave letterMergeSave=ToSave(letterMerge);
			ApiResponse<LetterMergeWhole>? apiResponse=SetupListCalls.Save(new SetupListSave<LetterMergeWhole>(letterMerge,
				SetupListCalls.ToText(letterMergeSave)+string.Join("\n",listNames),"letter merge",ApiOperations.SaveLetterMerge,whole => {
					letterMergeSave.Fields=ToFields(listNames,whole);
					return letterMergeSave;
				})
			{
				OperationRead=letterMergeOld==null ? null : ApiOperations.GetLetterMergeWhole,
				PathValues=letterMergeOld==null ? null : SetupListCalls.Path("LetterMergeNum",letterMerge.LetterMergeNum),
				IsPathOfReadOnly=true,
				FuncIsAsWanted=x => IsSame(x,letterMerge) && GetNames(x).SequenceEqual(listNames,StringComparer.Ordinal),
				FuncIsAsLoaded=x => IsSame(x,letterMergeOld!)
					&& GetNames(x).OrderBy(y => y,StringComparer.Ordinal).SequenceEqual(listNamesOld.OrderBy(y => y,StringComparer.Ordinal),StringComparer.Ordinal),
			});
			if(apiResponse!=null) {
				letterMerge.LetterMergeNum=apiResponse.Value!.LetterMergeNum??0;
			}
		}

		///<summary>With its fields (the program left them behind).</summary>
		public static void DeleteLetterMerge(long letterMergeNum) {
			SetupListCalls.Delete(ApiOperations.GetLetterMergeWhole,ApiOperations.DeleteLetterMerge,"LetterMergeNum",letterMergeNum);
		}

		private static LetterMergeSave ToSave(LetterMerge letterMerge) {
			return new LetterMergeSave {
				LetterMergeNum=SetupListCalls.ToKey(letterMerge.LetterMergeNum),
				Description=letterMerge.Description??"",
				TemplateName=letterMerge.TemplateName??"",
				DataFileName=letterMerge.DataFileName??"",
				Category=SetupListCalls.ToKey(letterMerge.Category),
				ImageFolder=SetupListCalls.ToKey(letterMerge.ImageFolder),
			};
		}

		private static bool IsSame(LetterMergeWhole letterMergeWhole,LetterMerge letterMerge) {
			return (letterMergeWhole.Description??"")==(letterMerge.Description??"") && (letterMergeWhole.TemplateName??"")==(letterMerge.TemplateName??"")
				&& (letterMergeWhole.DataFileName??"")==(letterMerge.DataFileName??"") && (letterMergeWhole.Category??0)==letterMerge.Category
				&& (letterMergeWhole.ImageFolder??0)==letterMerge.ImageFolder;
		}

		private static List<string> GetNames(LetterMergeWhole letterMergeWhole) {
			return (letterMergeWhole.Fields??new List<ApiLetterMergeField>()).Select(x => x.FieldName??"").ToList();
		}

		///<summary>The fields as rows: those already there keep theirs, unless the order would then differ (rows are read by their keys, and new ones come
		///last): then all are new, as the program writes them.</summary>
		private static List<LetterMergeFieldSave> ToFields(List<string> listNames,LetterMergeWhole? letterMergeWhole) {
			List<ApiLetterMergeField> listKept=new List<ApiLetterMergeField>();
			foreach(ApiLetterMergeField apiLetterMergeField in letterMergeWhole?.Fields??new List<ApiLetterMergeField>()) {
				if(listKept.Count<listNames.Count && (apiLetterMergeField.FieldName??"")==listNames[listKept.Count]) {
					listKept.Add(apiLetterMergeField);
				}
			}
			return listNames.Select((name,i) => new LetterMergeFieldSave { FieldName=name,FieldNum=i<listKept.Count ? listKept[i].FieldNum : null }).ToList();
		}
		#endregion Letter merges

		#region Pharmacies
		///<summary>Saves the pharmacy with its clinics. listClinicNumsOld are the links the window loaded, which are only those of clinics the user may see, and
		///listClinicNums what they become: the links of other clinics stay. pharmacyOld is null for a new one, whose key is put into it.</summary>
		public static void SavePharmacy(Pharmacy pharmacy,Pharmacy? pharmacyOld,List<long> listClinicNums,List<long> listClinicNumsOld) {
			List<long> listClinicNumsRemoved=listClinicNumsOld.Except(listClinicNums).ToList();
			PharmacySave pharmacySave=new PharmacySave {
				PharmacyNum=SetupListCalls.ToKey(pharmacy.PharmacyNum),
				StoreName=pharmacy.StoreName??"",
				Phone=pharmacy.Phone??"",
				Fax=pharmacy.Fax??"",
				Address=pharmacy.Address??"",
				Address2=pharmacy.Address2??"",
				City=pharmacy.City??"",
				State=pharmacy.State??"",
				Zip=pharmacy.Zip??"",
				Note=pharmacy.Note??"",
			};
			ApiResponse<PharmacyWhole>? apiResponse=SetupListCalls.Save(new SetupListSave<PharmacyWhole>(pharmacy,
				SetupListCalls.ToText(pharmacySave)+string.Join(",",listClinicNums.OrderBy(x => x))+"|"+string.Join(",",listClinicNumsRemoved.OrderBy(x => x)),
				"pharmacy",ApiOperations.SavePharmacy,whole => {
					List<PharmClinicSave> listPharmClinicSaves=GetClinics(whole).Where(x => !listClinicNumsRemoved.Contains(x.ClinicNum??0))
						.Select(x => new PharmClinicSave { PharmClinicNum=x.PharmClinicNum,ClinicNum=x.ClinicNum }).ToList();
					foreach(long clinicNum in listClinicNums.Distinct()) {
						if(!listPharmClinicSaves.Any(x => (x.ClinicNum??0)==clinicNum)) {
							listPharmClinicSaves.Add(new PharmClinicSave { ClinicNum=SetupListCalls.ToKey(clinicNum) });
						}
					}
					pharmacySave.Clinics=listPharmClinicSaves;
					return pharmacySave;
				})
			{
				OperationRead=pharmacyOld==null ? null : ApiOperations.GetPharmacyWhole,
				PathValues=pharmacyOld==null ? null : SetupListCalls.Path("PharmacyNum",pharmacy.PharmacyNum),
				IsPathOfReadOnly=true,
				FuncIsAsWanted=x => IsSame(x,pharmacy) && listClinicNums.All(y => GetClinics(x).Any(z => (z.ClinicNum??0)==y))
					&& !GetClinics(x).Any(y => listClinicNumsRemoved.Contains(y.ClinicNum??0)),
				FuncIsAsLoaded=x => IsSame(x,pharmacyOld!),
			});
			if(apiResponse!=null) {
				pharmacy.PharmacyNum=apiResponse.Value!.PharmacyNum??0;
			}
		}

		///<summary>With its links to clinics (the program left them behind).</summary>
		public static void DeletePharmacy(long pharmacyNum) {
			SetupListCalls.Delete(ApiOperations.GetPharmacyWhole,ApiOperations.DeletePharmacy,"PharmacyNum",pharmacyNum);
		}

		private static List<ApiPharmClinic> GetClinics(PharmacyWhole? pharmacyWhole) {
			return pharmacyWhole?.Clinics??new List<ApiPharmClinic>();
		}

		private static bool IsSame(PharmacyWhole pharmacyWhole,Pharmacy pharmacy) {
			return (pharmacyWhole.StoreName??"")==(pharmacy.StoreName??"") && (pharmacyWhole.Phone??"")==(pharmacy.Phone??"") && (pharmacyWhole.Fax??"")==(pharmacy.Fax??"")
				&& (pharmacyWhole.Address??"")==(pharmacy.Address??"") && (pharmacyWhole.Address2??"")==(pharmacy.Address2??"") && (pharmacyWhole.City??"")==(pharmacy.City??"")
				&& (pharmacyWhole.State??"")==(pharmacy.State??"") && (pharmacyWhole.Zip??"")==(pharmacy.Zip??"") && (pharmacyWhole.Note??"")==(pharmacy.Note??"");
		}
		#endregion Pharmacies

		#region Automation
		///<summary>Saves the automation with its conditions. automationOld is null for a new one. The new keys are put into the automation and into listNew's
		///conditions.</summary>
		public static void SaveAutomation(Automation automation,Automation? automationOld,List<AutomationCondition> listNew,List<AutomationCondition> listOld) {
			AutomationSave automationSave=ToSave(automation,listNew);
			string signature=SetupListCalls.ToText(automationSave);
			ApiResponse<AutomationWhole>? apiResponse=SetupListCalls.Save(new SetupListSave<AutomationWhole>(automation,signature,"automation",
				ApiOperations.SaveAutomation,whole => automationSave)
			{
				OperationRead=automationOld==null ? null : ApiOperations.GetAutomationWhole,
				PathValues=automationOld==null ? null : SetupListCalls.Path("AutomationNum",automation.AutomationNum),
				IsPathOfReadOnly=true,
				FuncIsAsWanted=x => SetupListCalls.ToText(ToSave(x))==signature,
				FuncIsAsLoaded=x => SetupListCalls.ToText(ToSave(x))
					==SetupListCalls.ToText(ToSave(automationOld!,listOld.OrderBy(y => y.AutomationConditionNum).ToList())),
			});
			if(apiResponse==null) {
				return;
			}
			automation.AutomationNum=apiResponse.Value!.AutomationNum??0;
			//The conditions are answered by key: the new ones, in the order sent, are those that were not sent with one.
			List<long> listKeysNew=(apiResponse.Value.Conditions??new List<ApiAutomationCondition>()).Select(x => x.AutomationConditionNum??0)
				.Where(x => !listNew.Any(y => y.AutomationConditionNum==x)).OrderBy(x => x).ToList();
			foreach(AutomationCondition automationCondition in listNew) {
				automationCondition.AutomationNum=automation.AutomationNum;
				if(automationCondition.AutomationConditionNum==0 && listKeysNew.Count>0) {
					automationCondition.AutomationConditionNum=listKeysNew[0];
					listKeysNew.RemoveAt(0);
				}
			}
		}

		public static void DeleteAutomation(long automationNum) {
			SetupListCalls.Delete(ApiOperations.GetAutomationWhole,ApiOperations.DeleteAutomation,"AutomationNum",automationNum);
		}

		private static AutomationSave ToSave(Automation automation,List<AutomationCondition> listAutomationConditions) {
			return new AutomationSave {
				AutomationNum=SetupListCalls.ToKey(automation.AutomationNum),
				Description=automation.Description??"",
				Autotrigger=automation.Autotrigger.ToString(),
				ProcCodes=automation.ProcCodes??"",
				AutoAction=automation.AutoAction.ToString(),
				SheetDefNum=SetupListCalls.ToKey(automation.SheetDefNum),
				CommType=SetupListCalls.ToKey(automation.CommType),
				MessageContent=automation.MessageContent??"",
				AppointmentTypeNum=SetupListCalls.ToKey(automation.AppointmentTypeNum),
				PatStatus=automation.PatStatus.ToString(),
				Conditions=listAutomationConditions.Select(x => new AutomationConditionSave {
					AutomationConditionNum=SetupListCalls.ToKey(x.AutomationConditionNum),
					CompareField=x.CompareField.ToString(),
					Comparison=x.Comparison.ToString(),
					CompareString=x.CompareString??"",
				}).ToList(),
			};
		}

		private static AutomationSave ToSave(AutomationWhole automationWhole) {
			return new AutomationSave {
				AutomationNum=automationWhole.AutomationNum,
				Description=automationWhole.Description??"",
				Autotrigger=automationWhole.Autotrigger,
				ProcCodes=automationWhole.ProcCodes??"",
				AutoAction=automationWhole.AutoAction,
				SheetDefNum=automationWhole.SheetDefNum,
				CommType=automationWhole.CommType,
				MessageContent=automationWhole.MessageContent??"",
				AppointmentTypeNum=automationWhole.AppointmentTypeNum,
				PatStatus=automationWhole.PatStatus,
				Conditions=(automationWhole.Conditions??new List<ApiAutomationCondition>()).OrderBy(x => x.AutomationConditionNum).Select(x => new AutomationConditionSave {
					AutomationConditionNum=x.AutomationConditionNum,CompareField=x.CompareField,Comparison=x.Comparison,CompareString=x.CompareString??"" }).ToList(),
			};
		}
		#endregion Automation

		#region Chart views
		///<summary>Saves the chart view with its columns, in their order. chartViewOld is null for a new one, whose key and place (last) are put into it.
		///listOld are the columns the window loaded: the chart's default ones, which have no key, for a view that has none.</summary>
		public static void SaveChartView(ChartView chartView,ChartView? chartViewOld,List<DisplayField> listNew,List<DisplayField> listOld) {
			//the list in memory from the API is without the flags: then nobody changed them
			if(!Rows.ApiLeftOut.IsNotKnown(chartView,nameof(ChartView.OrionStatusFlags)) && (chartViewOld==null || !Rows.ApiLeftOut.IsNotKnown(chartViewOld,nameof(ChartView.OrionStatusFlags)))
				&& chartView.OrionStatusFlags!=(chartViewOld?.OrionStatusFlags??OrionStatus.None))
			{
				throw new InvalidOperationException("ChartView: the OpenPMS API does not serve the changed OrionStatusFlags.");
			}
			ChartViewSave chartViewSave=ToSave(chartView,listNew);
			string signature=SetupListCalls.ToText(chartViewSave);
			List<DisplayField> listStored=listOld.Any(x => x.DisplayFieldNum==0) ? new List<DisplayField>() : listOld;
			ApiResponse<ChartViewWhole>? apiResponse=SetupListCalls.Save(new SetupListSave<ChartViewWhole>(chartView,signature,"chart view",ApiOperations.SaveChartView,
				whole => {
					//A column set back to its default is a new row beside those the view has: only a key the view still has is sent.
					foreach(DisplayFieldSave displayFieldSave in chartViewSave.DisplayFields) {
						if(whole==null || !(whole.DisplayFields??new List<ApiDisplayField>()).Any(x => x.DisplayFieldNum==displayFieldSave.DisplayFieldNum)) {
							displayFieldSave.DisplayFieldNum=null;
						}
					}
					return chartViewSave;
				})
			{
				OperationRead=chartViewOld==null ? null : ApiOperations.GetChartViewWhole,
				PathValues=chartViewOld==null ? null : SetupListCalls.Path("ChartViewNum",chartView.ChartViewNum),
				IsPathOfReadOnly=true,
				FuncIsAsWanted=x => SetupListCalls.ToText(ToSave(x))==signature,
				FuncIsAsLoaded=x => SetupListCalls.ToText(ToSave(x))==SetupListCalls.ToText(ToSave(chartViewOld!,listStored)),
			});
			if(apiResponse==null) {
				return;
			}
			chartView.ChartViewNum=apiResponse.Value!.ChartViewNum??0;
			chartView.ItemOrder=apiResponse.Value.ItemOrder??chartView.ItemOrder;
		}

		public static void DeleteChartView(long chartViewNum) {
			SetupListCalls.Delete(ApiOperations.GetChartViewWhole,ApiOperations.DeleteChartView,"ChartViewNum",chartViewNum);
		}

		///<summary>All the views in their new order; the one the user moved is named in the security log.</summary>
		public static void SetChartViewOrder(List<ChartView> listChartViews,long chartViewNumMoved) {
			SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.SetChartViewOrder) { Body=new SetChartViewOrderRequest {
				ChartViewNums=listChartViews.Select(x => x.ChartViewNum).ToList(),MovedChartViewNum=chartViewNumMoved } });
		}

		private static ChartViewSave ToSave(ChartView chartView,List<DisplayField> listDisplayFields) {
			return new ChartViewSave {
				ChartViewNum=SetupListCalls.ToKey(chartView.ChartViewNum),
				Description=chartView.Description??"",
				ProcStatuses=SetupListCalls.ToFlagNames(chartView.ProcStatuses),
				ObjectTypes=SetupListCalls.ToFlagNames(chartView.ObjectTypes),
				ShowProcNotes=chartView.ShowProcNotes,
				IsAudit=chartView.IsAudit,
				SelectedTeethOnly=chartView.SelectedTeethOnly,
				DatesShowing=chartView.DatesShowing.ToString(),
				IsTpCharting=chartView.IsTpCharting,
				DisplayFields=listDisplayFields.Select(x => new DisplayFieldSave {
					DisplayFieldNum=SetupListCalls.ToKey(x.DisplayFieldNum),
					InternalName=x.InternalName??"",
					Description=x.Description??"",
					ColumnWidth=x.ColumnWidth,
					PickList=x.PickList??"",
					DescriptionOverride=x.DescriptionOverride??"",
				}).ToList(),
			};
		}

		private static ChartViewSave ToSave(ChartViewWhole chartViewWhole) {
			string operationId=ApiOperations.GetChartViewWhole.OperationId;
			return new ChartViewSave {
				ChartViewNum=chartViewWhole.ChartViewNum,
				Description=chartViewWhole.Description??"",
				//Through the enum: the names' order is the program's, and All or None are the bits they stand for.
				ProcStatuses=SetupListCalls.ToFlagNames(SetupListCalls.FromFlagNames<ChartViewProcStat>(chartViewWhole.ProcStatuses,operationId,"ProcStatuses")),
				ObjectTypes=SetupListCalls.ToFlagNames(SetupListCalls.FromFlagNames<ChartViewObjs>(chartViewWhole.ObjectTypes,operationId,"ObjectTypes")),
				ShowProcNotes=chartViewWhole.ShowProcNotes??false,
				IsAudit=chartViewWhole.IsAudit??false,
				SelectedTeethOnly=chartViewWhole.SelectedTeethOnly??false,
				DatesShowing=chartViewWhole.DatesShowing,
				IsTpCharting=chartViewWhole.IsTpCharting??false,
				DisplayFields=(chartViewWhole.DisplayFields??new List<ApiDisplayField>()).Select(x => new DisplayFieldSave { DisplayFieldNum=x.DisplayFieldNum,
					InternalName=x.InternalName??"",Description=x.Description??"",ColumnWidth=x.ColumnWidth??0,PickList=x.PickList??"",
					DescriptionOverride=x.DescriptionOverride??"" }).ToList(),
			};
		}
		#endregion Chart views

		#region Auto notes
		///<summary>The note with its procedure codes (AutoNoteProcCodes.Tidy's text), the changed fields alone. autoNoteOld is null for a new note, which gets its number.
		///</summary>
		public static void SaveAutoNote(AutoNote autoNote,AutoNote? autoNoteOld,string procCodes,string procCodesOld) {
			if(autoNoteOld==null) {
				AutoNoteCreate autoNoteCreate=new AutoNoteCreate { AutoNoteName=autoNote.AutoNoteName??"",MainText=autoNote.MainText??"",
					Category=SetupListCalls.ToKey(autoNote.Category),ProcCodes=procCodes };
				ApiAutoNote apiAutoNote=SetupListCalls.Save(new SetupListSave<ApiAutoNote>(autoNote,SetupListCalls.ToText(autoNoteCreate),"auto note",ApiOperations.CreateAutoNote,
					x => autoNoteCreate))!.Value!;
				autoNote.AutoNoteNum=apiAutoNote.AutoNoteNum>0 ? apiAutoNote.AutoNoteNum.Value
					: throw Rows.ApiRowValues.MakeInvalidAnswer(ApiOperations.CreateAutoNote.OperationId,nameof(AutoNote.AutoNoteNum));
				return;
			}
			JsonObject jsonObjectBody=new JsonObject();
			if((autoNote.AutoNoteName??"")!=(autoNoteOld.AutoNoteName??"")) {
				jsonObjectBody[nameof(AutoNoteUpdate.AutoNoteName)]=autoNote.AutoNoteName??"";
			}
			if((autoNote.MainText??"")!=(autoNoteOld.MainText??"")) {
				jsonObjectBody[nameof(AutoNoteUpdate.MainText)]=autoNote.MainText??"";
			}
			if(autoNote.Category!=autoNoteOld.Category) {
				jsonObjectBody[nameof(AutoNoteUpdate.Category)]=SetupListCalls.ToKey(autoNote.Category);
			}
			if(procCodes!=procCodesOld) {
				jsonObjectBody[nameof(AutoNoteUpdate.ProcCodes)]=procCodes;
			}
			SetupListCalls.Save(new SetupListSave<ApiAutoNote>(autoNote,jsonObjectBody.ToJsonString(),"auto note",ApiOperations.UpdateAutoNote,x => jsonObjectBody) {
				OperationRead=ApiOperations.GetAutoNote,
				PathValues=SetupListCalls.Path("AutoNoteNum",autoNote.AutoNoteNum),
				FuncIsAsWanted=x => IsSameAutoNote(x,autoNote,procCodes),
				FuncIsAsLoaded=x => IsSameAutoNote(x,autoNoteOld,procCodesOld),
			});
		}

		private static bool IsSameAutoNote(ApiAutoNote apiAutoNote,AutoNote autoNote,string procCodes) {
			return (apiAutoNote.AutoNoteName??"")==(autoNote.AutoNoteName??"") && (apiAutoNote.MainText??"")==(autoNote.MainText??"")
				&& (apiAutoNote.Category??0)==autoNote.Category && (apiAutoNote.ProcCodes??"")==procCodes;
		}

		///<summary>Only the category, whatever else someone changed: it is read and sent with the read's ETag.</summary>
		public static void UpdateAutoNoteCategory(long autoNoteNum,long category) {
			Dictionary<string,long> dictPath=SetupListCalls.Path("AutoNoteNum",autoNoteNum);
			ApiResponse<ApiAutoNote> apiResponse=SetupListCalls.Send<ApiAutoNote>(new ApiCall(ApiOperations.GetAutoNote) { PathValues=dictPath });
			SetupListCalls.Send<ApiAutoNote>(new ApiCall(ApiOperations.UpdateAutoNote) { PathValues=dictPath,IfMatch=apiResponse.ETag,
				Body=new JsonObject { ["Category"]=SetupListCalls.ToKey(category) } });
		}

		///<summary>Adds the notes and prompts of a file; the API leaves out a prompt that is there already and renames one that only has the name of one. Returns
		///how many of each were added. saved: the lists read from the file, for the same import sent again.</summary>
		public static (int countAutoNotes,int countAutoNoteControls) ImportAutoNotes(object saved,List<SerializableAutoNote> listAutoNotes,
			List<SerializableAutoNoteControl> listAutoNoteControls)
		{
			ImportAutoNotesRequest importAutoNotesRequest=new ImportAutoNotesRequest {
				AutoNotes=listAutoNotes.Select(x => new ImportAutoNotesRequestAutoNotesItem { AutoNoteName=x.AutoNoteName??"",MainText=x.MainText??"" }).ToList(),
				AutoNoteControls=listAutoNoteControls.Select(x => new ImportAutoNotesRequestAutoNoteControlsItem { Descript=x.Descript??"",ControlType=x.ControlType??"",
					ControlLabel=x.ControlLabel??"",ControlOptions=x.ControlOptions??"" }).ToList(),
			};
			ImportAutoNotesResponse importAutoNotesResponse=SetupListCalls.SendAsking<ImportAutoNotesResponse>(saved,() => new ApiCall(ApiOperations.ImportAutoNotes),
				importAutoNotesRequest,SetupListCalls.ToText(importAutoNotesRequest),null).Value!;
			return (importAutoNotesResponse.AutoNotes,importAutoNotesResponse.AutoNoteControls);
		}
		#endregion Auto notes

		#region HL7 messages
		///<summary>The note alone: whatever the HL7 service wrote to the message meanwhile (its status) stays.</summary>
		public static void SetHL7MsgNote(HL7Msg hL7MsgShown,string note) {
			Dictionary<string,long> dictPath=SetupListCalls.Path("HL7MsgNum",hL7MsgShown.HL7MsgNum);
			HL7Msg hL7Msg=hL7MsgShown.Copy();
			hL7Msg.Note=note;
			HL7Msg ToNote(ApiHL7Msg apiHL7Msg) => new HL7Msg { HL7MsgNum=hL7MsgShown.HL7MsgNum,Note=apiHL7Msg.Note??"" };//the note alone is compared
			ChangedFields.Save(hL7Msg,hL7MsgShown,"message",ApiOperations.SetHL7MsgNote,x => new JsonObject { [nameof(SetHL7MsgNoteRequest.Note)]=x.Note??"" },() => {
				ApiResponse<ApiHL7Msg> apiResponse=SetupListCalls.Send<ApiHL7Msg>(new ApiCall(ApiOperations.GetHL7Msg) { PathValues=dictPath });
				return (ToNote(apiResponse.Value!),apiResponse.ETag);
			},(body,eTag) => ToNote(SetupListCalls.Send<ApiHL7Msg>(new ApiCall(ApiOperations.SetHL7MsgNote) { PathValues=dictPath,IfMatch=eTag,Body=body }).Value!));
		}
		#endregion HL7 messages

		#region Several plain rows at once
		///<summary>Certifications of one category in their new order: those whose place changes are sent, and take it.</summary>
		public static void ReorderCerts(List<Cert> listCerts) {
			ReorderCertsRequest reorderCertsRequest=new ReorderCertsRequest();
			for(int i=0;i<listCerts.Count;i++) {
				if(listCerts[i].ItemOrder!=i) {
					reorderCertsRequest.Items.Add(new ReorderCertsRequestItemsItem { CertNum=listCerts[i].CertNum,ItemOrder=i });
				}
			}
			if(reorderCertsRequest.Items.Count==0) {
				return;
			}
			SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.ReorderCerts) { Body=reorderCertsRequest });
			for(int i=0;i<listCerts.Count;i++) {
				listCerts[i].ItemOrder=i;
			}
		}

		///<summary>The most plans one request takes.</summary>
		public const int PlanNumsMax=1000;

		///<summary>The override of the item becomes valueString for each of the plans, or is removed (null). More plans than one request takes go in several:
		///each plan's override is a setting of its own.</summary>
		public static void SetInsPlanPreferences(long fKey,InsPlanPrefFKeyType insPlanPrefFKeyType,List<long> listPlanNums,string? valueString) {
			foreach(long[] arrayPlanNums in listPlanNums.Distinct().Chunk(PlanNumsMax)) {
				SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.SetInsPlanPreferences) { Body=new JsonObject {
					["PlanNums"]=new JsonArray(arrayPlanNums.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()),
					["FKeyType"]=insPlanPrefFKeyType.ToString(),
					["FKey"]=fKey,
					["ValueString"]=valueString,
				} });
			}
		}
		#endregion Several plain rows at once
	}
}
