// MA-ROUTE-ROWS (docs/specs/api-patients.md, 3.12, 3.13 and 7.1): what a filled sheet or eForm says of its patient in one save (importPatientForm), Database Maintenance's
// checks that write patients (runPatientsMaintenanceCheck), and the line of a masked number that staff looked at (logPatientFieldView).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>Which way a form is imported, by the names of importPatientForm.</summary>
	public enum PatientFormSource {
		///<summary>Staff reviewed a sheet in the import window.</summary>
		Sheet,
		///<summary>Staff reviewed an eForm there.</summary>
		EForm,
		///<summary>An eForm's fields marked for it, when it is first saved.</summary>
		EFormAuto,
	}

	///<summary>EFORM-SERVER: an answer of an eForm that the API did not take over by itself (Waits of importPatientForm): a person looks at it with Import on the form.</summary>
	public sealed class PatientFormWaiting {
		public long EFormFieldNum { get; set; }
		///<summary>As the API says it. A later one may have more.</summary>
		public string Reason { get; set; }="";
		///<summary>Of an allergy, a problem or a medication.</summary>
		public string Name { get; set; }="";
		public long AllergyNum { get; set; }
		public long DiseaseNum { get; set; }
	}

	///<summary>What an import takes over from a form. Insurance and the mark on the form are saves of their own.</summary>
	public sealed class PatientFormSave {
		///<summary>What the window holds: an import whose answer never came is sent again with the same key by it.</summary>
		public object Saved { get; }
		public PatientFormSource Source { get; }
		///<summary>The sheet's number, or the eForm's.</summary>
		public long FormNum { get; }
		public Patient Patient { get; }
		public Patient PatientOld { get; }
		///<summary>Its emergency contact alone is looked at; null for none.</summary>
		public PatientNote? PatientNote { get; set; }
		public PatientNote? PatientNoteOld { get; set; }
		public bool IsAddressSameForFamily { get; set; }
		///<summary>Name and value; an empty value removes the field.</summary>
		public List<(string name,string value)> PatFields { get; set; }=new List<(string,string)>();
		///<summary>The source the patient was referred from, 0 for none.</summary>
		public long ReferralNum { get; set; }
		///<summary>READS-FORMS: the birth date or the Social Security number, by its column, which the user may not see and which the form takes away. Without the stored value nobody here can tell that as a change.</summary>
		public List<string> HiddenCleared { get; set; }=new List<string>();
		///<summary>The medical history and vital signs of the form, saved last in the same save, once the chart's clinical records are saved through the API too; null when
		///they are not. Not for EFormAuto.</summary>
		public ImportHealthHistoryRequest? Health { get; set; }
		///<summary>What the import window changed with other saves before this one, for the form's one line in the Audit Trail: a row's name, its old and its new
		///value.</summary>
		public List<(string name,string valueOld,string valueNew)> OtherChanges { get; set; }=new List<(string,string,string)>();

		public PatientFormSave(object saved,PatientFormSource patientFormSource,long formNum,Patient patient,Patient patientOld) {
			Saved=saved;
			Source=patientFormSource;
			FormNum=formNum;
			Patient=patient;
			PatientOld=patientOld;
		}
	}

	public static class PatientImports {
		#region A filled form
		private static readonly HashSet<string> _hashSetPatientColumns=new HashSet<string>(StringComparer.Ordinal) { nameof(Patient.LName),nameof(Patient.FName),
			nameof(Patient.MiddleI),nameof(Patient.Preferred),nameof(Patient.Gender),nameof(Patient.Position),nameof(Patient.Birthdate),nameof(Patient.SSN),nameof(Patient.WkPhone),
			nameof(Patient.WirelessPhone),nameof(Patient.Email),nameof(Patient.PreferContactMethod),nameof(Patient.PreferConfirmMethod),nameof(Patient.PreferRecallMethod),
			nameof(Patient.StudentStatus),nameof(Patient.Address),nameof(Patient.Address2),nameof(Patient.City),nameof(Patient.State),nameof(Patient.Zip),nameof(Patient.HmPhone) };
		///<summary>What importPatientForm takes of the window's other rows.</summary>
		private const int OTHER_CHANGES_MAX=200;
		private const int OTHER_NAME_LENGTH_MAX=255;
		private const int OTHER_VALUE_LENGTH_MAX=4000;
		private static readonly string[] _arrayNoteColumns=new[] { nameof(PatientNote.ICEName),nameof(PatientNote.ICEPhone) };

		///<summary>Whether a field of the import window is saved, and logged, by importPatientForm. The patient fields' rows are the window's to know.</summary>
		public static bool IsField(string fieldName) {
			return _hashSetPatientColumns.Contains(fieldName) || _arrayNoteColumns.Contains(fieldName) || fieldName=="StateNoValidation" || fieldName=="referredFrom";
		}

		///<summary>Whether importPatientForm takes these rows of the window for its line. If not, the program writes a line for them.</summary>
		public static bool CanLogOther(List<(string name,string valueOld,string valueNew)> listChanges) {
			return listChanges.Count<=OTHER_CHANGES_MAX && listChanges.All(x => x.name.Trim()!="" && x.name.Length<=OTHER_NAME_LENGTH_MAX && x.valueOld.Length<=OTHER_VALUE_LENGTH_MAX
				&& x.valueNew.Length<=OTHER_VALUE_LENGTH_MAX);
		}

		///<summary>Saves it, with its log lines. A field someone else changed since the window read the patient is refused with its name, as everywhere in the area; one
		///that is stored already is no change. Returns null when the form says nothing new, and nothing is sent. Throws ApiException.</summary>
		public static PatientFormImported? ImportForm(PatientFormSave patientFormSave) {
			PatientCalls.IsRouted();//throws when the API cannot be used
			JsonObject jsonObjectWanted=ToBody(patientFormSave,isCompared:false);
			if(jsonObjectWanted.Count==2) {//its source and number alone
				return null;
			}
			//Sent before without an answer: the same request goes again with its key, so a source is not attached twice.
			ApiSession apiSession=SetupListCalls.GetSession();
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(patientFormSave.Saved);
			string signature=jsonObjectWanted.ToJsonString();
			if(apiKeptSave==null || apiKeptSave.Signature!=signature) {
				JsonObject jsonObjectBody=ToBody(patientFormSave,isCompared:true);
				if(jsonObjectBody.Count==2 && apiKeptSave==null) {
					return null;//stored already
				}
				apiKeptSave=new ApiKeptSave(signature,"",jsonObjectBody,apiKeptSave?.IdempotencyKey);
			}
			PatientFormImported patientFormImported=ApiKeptSaves.Send<PatientFormImported>(apiSession,patientFormSave.Saved,apiKeptSave,
				new ApiCall(ApiOperations.ImportPatientForm) { PathValues=SetupListCalls.Path("PatNum",patientFormSave.Patient.PatNum),Body=apiKeptSave.Body }).Value!;
			apiSession.KeptSaves.Forget(patientFormSave.Saved);
			return patientFormImported;
		}

		///<summary>The answer to another request with the key of an earlier one. It does not say that the earlier one is stored: it can be running still, or was cut off.</summary>
		public const string CodeOtherRequest="idempotency_mismatch";

		///<summary>Of the columns that row changes of rowOld: those that rowNow has as row, and those that it has as rowOld still.</summary>
		public static (List<string> listAsRow,List<string> listAsRowOld) CompareWithChart(TableBase row,TableBase rowOld,TableBase rowNow) {
			List<string> listAsRow=new List<string>();
			List<string> listAsRowOld=new List<string>();
			foreach(ApiRowField apiRowField in PatientCalls.GetChanged(ApiRowTables.Get(row.GetType()),row,rowOld)) {
				object? valueNow=ApiRowValues.FromField(apiRowField,rowNow);
				if(ApiRowValues.AreEqual(apiRowField,valueNow,ApiRowValues.FromField(apiRowField,row))) {
					listAsRow.Add(apiRowField.Column.Name);
				}
				else if(ApiRowValues.AreEqual(apiRowField,valueNow,ApiRowValues.FromField(apiRowField,rowOld))) {
					listAsRowOld.Add(apiRowField.Column.Name);
				}
			}
			return (listAsRow,listAsRowOld);
		}

		///<summary>For an import that is tried again after no answer came. row: what the first try asked for, which rowOld was before it. Each changed column that somebody has entered since, as rowNow says, is set back
		///to rowOld's, so that it is no change any more. Returns their names.</summary>
		public static List<string> LeaveEnteredSince(TableBase row,TableBase rowOld,TableBase rowNow) {
			List<string> listEntered=new List<string>();
			foreach(ApiRowField apiRowField in PatientCalls.GetChanged(ApiRowTables.Get(row.GetType()),row,rowOld)) {
				object? valueNow=ApiRowValues.FromField(apiRowField,rowNow);
				if(ApiRowValues.AreEqual(apiRowField,valueNow,ApiRowValues.FromField(apiRowField,rowOld)) || ApiRowValues.AreEqual(apiRowField,valueNow,ApiRowValues.FromField(apiRowField,row))) {
					continue;
				}
				apiRowField.FieldInfo.SetValue(row,apiRowField.FieldInfo.GetValue(rowOld));
				listEntered.Add(apiRowField.Column.Name);
			}
			return listEntered;
		}

		///<summary>READS-SETUP: the form counts as imported, with its line in the Audit Trail. After everything that the import saves, also when that was nothing. Throws ApiException.</summary>
		public static void MarkImported(long patNum,PatientFormSource patientFormSource,long formNum) {
			PatientCalls.IsRouted();//throws when the API cannot be used
			SetupListCalls.Send<PatientFormImported>(new ApiCall(ApiOperations.ImportPatientForm) { PathValues=SetupListCalls.Path("PatNum",patNum),
				Body=new JsonObject { ["Source"]=patientFormSource.ToString(),[patientFormSource==PatientFormSource.Sheet ? "SheetNum" : "EFormNum"]=formNum,["IsImported"]=true } });
		}

		///<summary>EFORM-SERVER: the API imports the eForm as it has it stored, filling gaps and adding, and answers what waits for a person. Once: asked again it writes nothing and says what waits now. Only where
		///EFormImport.IsImportedFromForm says so; an earlier API refuses it. Throws ApiException.</summary>
		public static List<PatientFormWaiting> ImportFromForm(long patNum,long eFormNum) {
			PatientCalls.IsRouted();//throws when the API cannot be used
			JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.ImportPatientForm) { PathValues=SetupListCalls.Path("PatNum",patNum),
				Body=new JsonObject { ["Source"]=PatientFormSource.EFormAuto.ToString(),["EFormNum"]=eFormNum,["FromForm"]=true } }).Value!;
			List<PatientFormWaiting> listWaits=new List<PatientFormWaiting>();
			foreach(JsonObject jsonObjectWait in (jsonObject["Waits"] as JsonArray)?.OfType<JsonObject>()??Enumerable.Empty<JsonObject>()) {
				long GetNum(string name) => jsonObjectWait[name] is JsonValue jsonValue && jsonValue.TryGetValue(out long num) ? num : 0;
				string GetText(string name) => jsonObjectWait[name] is JsonValue jsonValue && jsonValue.TryGetValue(out string? text) ? text??"" : "";
				listWaits.Add(new PatientFormWaiting { EFormFieldNum=GetNum("EFormFieldNum"),AllergyNum=GetNum("AllergyNum"),DiseaseNum=GetNum("DiseaseNum"),Reason=GetText("Reason"),Name=GetText("Name") });
			}
			return listWaits;
		}

		///<summary>isCompared: without the fields that are stored already, and refused when someone else changed one (each row is read).</summary>
		private static JsonObject ToBody(PatientFormSave patientFormSave,bool isCompared) {
			JsonObject jsonObjectBody=new JsonObject { ["Source"]=patientFormSave.Source.ToString(),
				[patientFormSave.Source==PatientFormSource.Sheet ? "SheetNum" : "EFormNum"]=patientFormSave.FormNum };
			AddRow(jsonObjectBody,"Patient",patientFormSave.Patient,patientFormSave.PatientOld,_hashSetPatientColumns,"patient",isCompared);
			foreach(string column in patientFormSave.HiddenCleared) {
				if(!jsonObjectBody.ContainsKey("Patient")) {
					jsonObjectBody["Patient"]=new JsonObject();
				}
				jsonObjectBody["Patient"]![column]=column==nameof(Patient.SSN) ? "" : null;
			}
			if(patientFormSave.PatientNote!=null && patientFormSave.PatientNoteOld!=null) {
				AddRow(jsonObjectBody,"Note",patientFormSave.PatientNote,patientFormSave.PatientNoteOld,_arrayNoteColumns,"patient's note",isCompared);
			}
			if(patientFormSave.IsAddressSameForFamily) {
				jsonObjectBody["IsAddressSameForFamily"]=true;
			}
			if(patientFormSave.PatFields.Count>0) {
				jsonObjectBody["PatFields"]=new JsonArray(patientFormSave.PatFields.Select(x => (JsonNode?)new JsonObject { ["FieldName"]=x.name,["FieldValue"]=x.value }).ToArray());
			}
			if(patientFormSave.ReferralNum!=0) {
				jsonObjectBody["ReferralNum"]=patientFormSave.ReferralNum;
			}
			if(patientFormSave.OtherChanges.Count>0) {
				jsonObjectBody["OtherChanges"]=new JsonArray(patientFormSave.OtherChanges.Select(x => (JsonNode?)new JsonObject { ["Field"]=x.name,
					//The number itself is never sent for a log line: the API writes "SSN changed".
					["From"]=x.name==nameof(Patient.SSN) ? "" : x.valueOld,["To"]=x.name==nameof(Patient.SSN) ? "" : x.valueNew }).ToArray());
			}
			if(patientFormSave.Health!=null && HealthImports.ToFormPart(patientFormSave.Health) is JsonObject jsonObjectHealth && jsonObjectHealth.Count>0) {
				jsonObjectBody["Health"]=jsonObjectHealth;
			}
			return jsonObjectBody;
		}

		private static void AddRow(JsonObject jsonObjectBody,string name,TableBase row,TableBase rowOld,ICollection<string> collectionColumns,string what,bool isCompared) {
			ApiRowTable apiRowTable=ApiRowTables.Get(row.GetType());
			List<ApiRowField> listFields=PatientCalls.GetChanged(apiRowTable,row,rowOld);
			string? columnNotTaken=listFields.Select(x => x.Column.Name).FirstOrDefault(x => !collectionColumns.Contains(x));
			if(columnNotTaken!=null) {
				throw new InvalidOperationException(apiRowTable.TableName+"."+columnNotTaken+" is not saved with a form.");
			}
			if(isCompared && listFields.Count>0) {
				Dictionary<string,long> dictPath=SetupListCalls.Path(apiRowTable.Key,(long)apiRowTable.FieldKey.GetValue(row)!);
				listFields=PatientCalls.GetToSend(apiRowTable,row,rowOld,listFields,PatientCalls.Read(apiRowTable.Get!,dictPath).Value!,apiRowTable.Get!.OperationId,what,
					ApiOperations.ImportPatientForm);
			}
			if(listFields.Count>0) {
				jsonObjectBody[name]=PatientCalls.ToBody(apiRowTable,row,listFields);
			}
		}
		#endregion A filled form

		#region A masked number shown
		///<summary>Where a masked number is shown, by the names of logPatientFieldView.</summary>
		public enum FieldViewPlace {
			PatientEdit,
			FamilyModule,
			ChartModule,
			PatientSelect,
			AppointmentEdit,
			InsVerificationList,
			FormImport,
			AdvertisingPatientList,
			MedLabEdit,
			Infobutton,
			ScreeningEdit,
			CloneAdd,
			ReferralEdit,
			PatientEmailShared,
			PatientStatusTool,
			EhrPatientList,
		}

		///<summary>The Audit Trail's line when staff ask to see a masked Social Security number (else birth date). It is written before the number is shown: throws
		///ApiException when it cannot be.</summary>
		public static void LogFieldView(long patNum,bool isSsn,FieldViewPlace fieldViewPlace) {
			PatientCalls.PostPat<ApiEmpty>(ApiOperations.LogPatientFieldView,patNum,new LogPatientFieldViewRequest { Field=isSsn ? "SSN" : "Birthdate",Place=fieldViewPlace.ToString() });
		}

		///<summary>READS-S3: the same where this computer does not have the value: the API writes the line and then answers it. Only the member asked for is there.</summary>
		public static PatientFieldShown ShowField(long patNum,bool isSsn,FieldViewPlace fieldViewPlace,long referralNum=0) {
			return PatientCalls.PostPat<PatientFieldShown>(ApiOperations.ShowPatientField,patNum,new ShowPatientFieldRequest { Field=isSsn ? "SSN" : "Birthdate",Place=fieldViewPlace.ToString(),
				ReferralNum=referralNum==0 ? (long?)null : referralNum });
		}
		#endregion A masked number shown

		#region Database maintenance
		///<summary>Whether a check of Database Maintenance that writes patients goes to the API: its Fix, and a Breakdown that writes. Check and any other Breakdown only
		///read, and stay the program's.</summary>
		public static bool IsMaintenanceRouted(DbmMode dbmMode,bool isBreakdownWriting=false) {
			return (dbmMode==DbmMode.Fix || (isBreakdownWriting && dbmMode==DbmMode.Breakdown)) && !PatientCalls.IsDirect();
		}

		///<summary>runPatientsMaintenanceCheck: the program's log text as the API answers it, or, when the API cannot run the check, a line naming it and the API's words
		///(no patient data), as the claims' checks do (ClaimsMaintenanceRouted.RunFix).</summary>
		public static string RunMaintenance(string checkName,DbmMode dbmMode,bool verbose) {
			try {
				PatientCalls.IsRouted();//throws when the API cannot be used
				return PatientCalls.Post<PatientsMaintenanceCheckResult>(ApiOperations.RunPatientsMaintenanceCheck,
					new RunPatientsMaintenanceCheckRequest { Check=checkName,Mode=dbmMode.ToString(),Verbose=verbose ? true : (bool?)null },timeout:PatientCalls.TimeoutMany).Log;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-ROWS: runPatientsMaintenanceCheck "+checkName+" ("+dbmMode.ToString()+") refused: "+ex.ToLogLine());
				return checkName+": "+Lans.g("FormDatabaseMaintenance","not fixed:")+" "+ex.Message+"\r\n";
			}
		}
		#endregion Database maintenance
	}
}
