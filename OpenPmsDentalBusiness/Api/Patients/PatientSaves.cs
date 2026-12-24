// MA-ROUTE-PAT (docs/specs/api-patients.md, sections 3.1 to 3.4 and 4.2): one patient's saves outside Edit Patient, through the OpenPMS API: the columns a
// window or a bridge changed, the notes, a status that follows from something else, a new patient's row, and what is kept beside the patient. The API writes
// the log lines, the phone index and the recalls.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>From what a patient's status follows, by the names of setPatientStatus.</summary>
	public enum PatientStatusReason {
		///<summary>An appointment made in the Other Appointments window.</summary>
		OtherAppointments,
		///<summary>An appointment made for a new patient in the Appointments module.</summary>
		NewAppointment,
		AppointmentMoved,
		///<summary>The automation action Change Patient Status.</summary>
		Automation,
		///<summary>An appointment made for a patient who was deleted meanwhile.</summary>
		AppointmentForDeleted,
	}

	public static class PatientSaves {
		private const string PATIENT="patient";
		///<summary>What the family, insurance and statements areas write; a change of one here is a caller that was forgotten.</summary>
		private static readonly string[] _arrayColumnsOfFamilies=new[] { nameof(Patient.Guarantor),nameof(Patient.SuperFamily) };

		#region The patient's row
		///<summary>Patients.Update: the columns that differ, and no copy to the family (the program's update copies nothing). Returns whether any did.</summary>
		public static bool Update(Patient patient,Patient patientOld) {
			List<ApiRowField> listChanged=PatientCalls.GetChanged(ApiRowTables.Get<Patient>(),patient,patientOld);
			string? columnOfFamilies=listChanged.Select(x => x.Column.Name).FirstOrDefault(x => _arrayColumnsOfFamilies.Contains(x));
			if(columnOfFamilies!=null) {
				throw new InvalidOperationException("patient."+columnOfFamilies+" is changed by the moves of families, not by an update.");
			}
			if(listChanged.Count==0) {
				return false;
			}
			PatientCalls.WithEmailRule(patient.Email,patient.PatNum,() => {
				//SameForFamily empty: left out, the API copies what the family shares.
				SaveColumns(patient,listChanged,patientOld);
				return true;
			});
			return true;
		}

		private static void SaveColumns(Patient patient,List<ApiRowField> listChanged,Patient patientOld) {
			PatientCalls.SaveChanged(ApiRowTables.Get<Patient>(),patient,listChanged,patientOld,PATIENT,new JsonObject { ["SameForFamily"]=new JsonArray() });
		}

		///<summary>Gives a patient without a Trophy folder this one, and returns the folder the patient has then: another computer's bridge may have been first.</summary>
		public static string SetTrophyFolder(long patNum,string trophyFolder) {
			string stored=PatientCalls.Post<PatientTrophyFolder>(ApiOperations.SetPatientTrophyFolder,new SetPatientTrophyFolderRequest { TrophyFolder=trophyFolder },
				"PatNum",patNum).TrophyFolder;
			if(stored.Trim()=="") {//the bridge would open the folder of all patients
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.SetPatientTrophyFolder.OperationId,nameof(Patient.TrophyFolder));
			}
			return stored;
		}

		///<summary>The name of the patient's image folder; a chart without one gets it, by the letters of the name and the number.</summary>
		public static string EnsureImageFolder(long patNum) {
			string imageFolder=PatientCalls.Post<PatientImageFolder>(ApiOperations.EnsurePatientImageFolder,null,"PatNum",patNum).ImageFolder;
			//It becomes a part of a path: one folder's name and nothing else.
			if(!CodeBase.PathInside.IsFileName(imageFolder) || imageFolder.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.EnsurePatientImageFolder.OperationId,nameof(Patient.ImageFolder));
			}
			return imageFolder;
		}
		#endregion The patient's row

		#region Notes
		private static readonly string[] _arrayNoteTexts=new[] { nameof(PatientNote.Medical),nameof(PatientNote.Service),nameof(PatientNote.MedicalComp),
			nameof(PatientNote.Treatment) };

		///<summary>PatientNotes.Update: the patient's own columns that differ, and the family's financial note, which the API keeps on the guarantor's row. A text that
		///differs only in its line ends is no change.</summary>
		public static void UpdateNote(PatientNote patientNote,PatientNote patientNoteOld) {
			bool isFamFinancialChanged=!IsSameText(patientNoteOld.FamFinancial,patientNote.FamFinancial);
			PatientNote patientNoteNew=patientNote.Copy();
			patientNoteNew.UserNumOrthoLocked=patientNoteOld.UserNumOrthoLocked;//the orthodontic chart's own (SetOrthoLock): no window saves it with a note
			List<ApiRowField> listChanged=PatientCalls.GetChanged(ApiRowTables.Get<PatientNote>(),patientNoteNew,patientNoteOld)
				.Where(x => !_arrayNoteTexts.Contains(x.Column.Name) || !IsSameText((string?)x.GetValue(patientNoteOld),(string?)x.GetValue(patientNoteNew))).ToList();
			PatientCalls.SaveChanged(ApiRowTables.Get<PatientNote>(),patientNoteNew,listChanged,patientNoteOld,"patient's note");
			if(isFamFinancialChanged) {
				SaveFamFinancial(patientNote.PatNum,patientNote.FamFinancial,patientNoteOld.FamFinancial);
			}
		}

		///<summary>Someone else's note is not overwritten, also not one written between the read and the save. Another part of the patient's note that was changed then
		///is no obstacle.</summary>
		private static void SaveFamFinancial(long patNum,string? textNew,string? textOld) {
			Dictionary<string,long> dictPath=SetupListCalls.Path("PatNum",patNum);
			for(int i=1;true;i++) {
				ApiResponse<JsonObject> apiResponse=PatientCalls.Read(ApiRowTables.Get<PatientNote>().Get!,dictPath);
				string textStored=(string?)apiResponse.Value![nameof(PatientNote.FamFinancial)]??"";
				if(IsSameText(textStored,textNew)) {
					return;
				}
				if(!IsSameText(textStored,textOld)) {
					throw PatientCalls.MakeChangedElsewhere(ApiOperations.SetPatientNoteFamilyFinancial,"patient's note",new[] { nameof(PatientNote.FamFinancial) });
				}
				try {
					SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.SetPatientNoteFamilyFinancial) { PathValues=dictPath,IfMatch=apiResponse.ETag,
						Body=new SetPatientNoteFamilyFinancialRequest { FamFinancial=textNew??"" } });
					return;
				}
				catch(ApiPreconditionFailedException) when(i<PatientCalls.READS_MAX) {
					//Changed between the read and the save: read again, which tells whether it was this text.
				}
			}
		}

		private static bool IsSameText(string? text1,string? text2) {
			return (text1??"").Replace("\r\n","\n")==(text2??"").Replace("\r\n","\n");
		}
		#endregion Notes

		#region The orthodontic chart's lock
		///<summary>patientnote.UserNumOrthoLocked as the program knows it (PatientNotes.ORTHO_LOCK_...). In the background: nobody waits for the answer.</summary>
		public static long GetOrthoLock(long patNum) {
			return ToUserNum(PatientCalls.Post<OrthoChartLock>(ApiOperations.GetOrthoChartLock,null,"PatNum",patNum,isBackground:true),ApiOperations.GetOrthoChartLock);
		}

		private static long ToUserNum(OrthoChartLock orthoChartLock,ApiOperation apiOperation) {
			return orthoChartLock.Holder switch {
				"Free" => PatientNotes.ORTHO_LOCK_NONE,
				"SameUserTakeover" => PatientNotes.ORTHO_LOCK_SAME_USER_TAKEOVER,
				"LocalSwitch" => PatientNotes.ORTHO_LOCK_LOCAL_SWITCH,
				"User" => orthoChartLock.UserNum??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"UserNum"),
				_ => throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Holder"),
			};
		}

		///<summary>Returns what is stored then. apiSigner: the person changed to in the chart's window, when they take the chart; null for the signed-in user.</summary>
		public static long SetOrthoLock(long patNum,long userNum,ApiSigner? apiSigner=null) {
			string holder=userNum switch {
				PatientNotes.ORTHO_LOCK_NONE => "Free",
				PatientNotes.ORTHO_LOCK_SAME_USER_TAKEOVER => "SameUserTakeover",
				PatientNotes.ORTHO_LOCK_LOCAL_SWITCH => "LocalSwitch",
				_ => "User",//the signed-in user, or apiSigner
			};
			ApiCall apiCall=new ApiCall(ApiOperations.SetOrthoChartLock) { Body=new SetOrthoChartLockRequest { Holder=holder },PathValues=SetupListCalls.Path("PatNum",patNum) };
			if(holder=="User") {
				ApiSigner.Put(apiCall,apiSigner);
			}
			return ToUserNum(SetupListCalls.Send<OrthoChartLock>(apiCall).Value!,ApiOperations.SetOrthoChartLock);
		}
		#endregion The orthodontic chart's lock

		#region A status that follows from something else
		///<summary>Gives the patient the status, with their recalls and the log line of its reason. The future appointments of a patient who died are the caller's to
		///delete afterwards; isDeletingFutureAppts says that staff agreed.</summary>
		public static void SetStatus(long patNum,PatientStatus patientStatus,PatientStatusReason patientStatusReason,bool isDeletingFutureAppts=false) {
			SetPatientStatusRequest setPatientStatusRequest=new SetPatientStatusRequest { PatStatus=patientStatus.ToString(),Reason=patientStatusReason.ToString() };
			if(isDeletingFutureAppts) {
				setPatientStatusRequest.DeleteFutureAppointments=true;
			}
			PatientCalls.PostPat<JsonObject>(ApiOperations.SetPatientStatus,patNum,setPatientStatusRequest);
		}
		#endregion A status that follows from something else

		#region A new patient
		///<summary>The row of a new patient from the Select Patient window, before Edit Patient opens on it: status Deleted until it is saved.</summary>
		public static Patient StartFromSelectPatient(string lName,string fName,DateTime birthdate,long priProv,long clinicNum) {
			StartPatientRequest startPatientRequest=new StartPatientRequest { From="SelectPatient",LName=lName,FName=fName,ClinicNum=SetupListCalls.ToKey(clinicNum) };
			if(birthdate.Year>=1880) {
				startPatientRequest.Birthdate=DateOnly.FromDateTime(birthdate);
			}
			if(priProv!=0) {
				startPatientRequest.PriProv=priProv;
			}
			return ToPatient(PatientCalls.Post<JsonObject>(ApiOperations.StartPatient,startPatientRequest),ApiOperations.StartPatient.OperationId);
		}

		///<summary>The same from the Family module: in the family of patNumJoin from the start, with what a member takes from that patient.</summary>
		public static Patient StartFromFamilyModule(long patNumJoin) {
			return ToPatient(PatientCalls.Post<JsonObject>(ApiOperations.StartPatient,new StartPatientRequest { From="FamilyModule",JoinPatNum=patNumJoin }),
				ApiOperations.StartPatient.OperationId);
		}

		///<summary>Edit Patient closed without a save: the row's referrals and pending insurance go, and it leaves the family; logged.</summary>
		public static void CancelNew(long patNum) {
			PatientCalls.PostPat(ApiOperations.CancelNewPatient,patNum);
		}

		///<summary>A Non-patient added from the patient list of an eForm (EFormInsPick), with the guarantor's address, home phone, provider and clinic.
		///eFormNum: the form its log line names, 0 for one not saved yet.</summary>
		public static Patient CreateFromEForm(Patient patient,long eFormNum=0) {
			JsonObject jsonObjectBody=new JsonObject();
			ApiRowTable apiRowTable=ApiRowTables.Get<Patient>();
			Patient patientEmpty=new Patient();
			foreach(ApiRowField apiRowField in apiRowTable.Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Create)
				&& !ApiRowValues.AreEqual(x,ApiRowValues.FromField(x,patient),ApiRowValues.FromField(x,patientEmpty))))
			{
				jsonObjectBody[apiRowField.Column.Name]=ApiRowValues.ToSend(apiRowTable,apiRowField,patient);
			}
			jsonObjectBody[nameof(Patient.PatStatus)]=patient.PatStatus.ToString();
			jsonObjectBody[nameof(Patient.Gender)]=patient.Gender.ToString();
			jsonObjectBody["DuplicateOk"]=true;//the window lists those there are
			jsonObjectBody["Source"]="EForm";
			if(eFormNum!=0) {
				jsonObjectBody["EFormNum"]=eFormNum;
			}
			ApiSession apiSession=SetupListCalls.GetSession();
			ApiKeptSave apiKeptSave=apiSession.KeptSaves.Get(patient)??new ApiKeptSave("","",jsonObjectBody);
			JsonObject jsonObject=ApiKeptSaves.Send<JsonObject>(apiSession,patient,apiKeptSave,new ApiCall(ApiOperations.CreatePatient) { Body=jsonObjectBody }).Value!;
			Patient patientStored=ToPatient(jsonObject,ApiOperations.CreatePatient.OperationId);
			apiSession.KeptSaves.Forget(patient);
			return patientStored;
		}

		///<summary>The patient of an answer. A birth date the user may not see is left out of it: the row has none then, and shows as the program masks it.</summary>
		public static Patient ToPatient(JsonObject jsonObject,string operationId) {
			JsonObject jsonObjectWhole=jsonObject;
			if(!jsonObject.ContainsKey(nameof(Patient.Birthdate))) {
				jsonObjectWhole=jsonObject.DeepClone().AsObject();
				jsonObjectWhole[nameof(Patient.Birthdate)]=null;
			}
			return (Patient)ApiRowValues.FromJson(ApiRowTables.Get<Patient>(),jsonObjectWhole,operationId);
		}
		#endregion A new patient

		#region Scheduling restrictions, races and EHR details
		///<summary>PatRestrictions.Upsert: a patient who has the restriction keeps it. Returns its number.</summary>
		public static long Restrict(long patNum,PatRestrict patRestrict) {
			PatRestriction? patRestriction=GetRestrictions(patNum,patRestrict).FirstOrDefault();
			return patRestriction?.PatRestrictionNum??PatientCalls.Rows<PatRestriction>().Insert(new PatRestriction { PatNum=patNum,PatRestrictType=patRestrict });
		}

		public static void RemoveRestriction(long patNum,PatRestrict patRestrict) {
			GetRestrictions(patNum,patRestrict).ForEach(PatientCalls.Rows<PatRestriction>().Delete);
		}

		private static List<PatRestriction> GetRestrictions(long patNum,PatRestrict patRestrict) {
			return PatientCalls.ListOf<PatRestriction>(ApiOperations.ListPatRestrictions,patNum).FindAll(x => x.PatRestrictType==patRestrict);
		}

		///<summary>PatRestrictions.InsertForFam: every member not restricted yet; returns them.</summary>
		public static List<long> RestrictFamily(long guarantor) {
			return PatientCalls.Post<PatientsChanged>(ApiOperations.RestrictFamilySchedules,new RestrictFamilySchedulesRequest { Guarantors=new List<long> { guarantor } }).PatNums;
		}

		///<summary>PatientRaces.Reconcile: the patient has these codes afterwards and no other.</summary>
		public static void ReplaceRaces(long patNum,IEnumerable<string> enumerableCodes) {
			PatientCalls.Post<JsonObject>(ApiOperations.ReplacePatientRaces,new ReplacePatientRacesRequest { PatNum=patNum,CdcrecCodes=enumerableCodes.Distinct().ToList() });
		}

		///<summary>EhrPatients.Update: the changed columns.</summary>
		public static void UpdateEhr(EhrPatient ehrPatient,EhrPatient ehrPatientOld) {
			PatientCalls.SaveChanged(ApiRowTables.Get<EhrPatient>(),ehrPatient,PatientCalls.GetChanged(ApiRowTables.Get<EhrPatient>(),ehrPatient,ehrPatientOld),ehrPatientOld,PATIENT);
		}
		#endregion Scheduling restrictions, races and EHR details

		#region PaySimple's customer number
		public static void SetPaySimpleCustomer(long patNum,long customerId) {
			PatientCalls.Post<JsonObject>(ApiOperations.SetPaySimpleCustomer,new SetPaySimpleCustomerRequest { PatNum=patNum,CustomerId=customerId });
		}

		public static void DeletePaySimpleCustomer(long customerId) {
			PatientCalls.Post<ApiEmpty>(ApiOperations.DeletePaySimpleCustomer,new DeletePaySimpleCustomerRequest { CustomerId=customerId });
		}
		#endregion PaySimple's customer number
	}
}
