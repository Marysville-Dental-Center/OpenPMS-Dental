// PLAIN-READS (docs/port-notes/PLAIN-READS.md): a patient, many patients and families as Patients.GetPat, GetLim, GetLimForPats, GetMultPats and GetFamilies read them from the database, here through the
// OpenPMS API. A birth date or a number that the user may not see is one that the row says it is without (Patient.IsBirthdateTold, IsSsnMasked).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbFamily=OpenPmsDentalBusiness.Family;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>What a birth date or a Social Security number is needed for although the user may not see it, and the API's plain answer is without it. For each the program reads the patient from the database until
	///an operation carries it. Only for a user without PatientDOBView or PatientSSNView: everybody else's rows come from the API.</summary>
	public enum HiddenValuesFor {
		///<summary>What is printed is printed in full (owner, 2026-12-27). Until getPatient answers for paper.</summary>
		Paper,
		///<summary>A claim form, a claim or a question about coverage that the program writes itself.</summary>
		Claim,
		///<summary>A message to another program by the practice's HL7 interface, or a health record for another practice or an authority.</summary>
		Message,
		///<summary>Electronic prescriptions: the service finds the patient by them.</summary>
		Prescription,
		///<summary>A letter or an e-mail whose text names the field, and the birth date that goes with a picture to be analysed.</summary>
		Letter,
		///<summary>The age on another day than today, where the program works it out itself.</summary>
		AgeOnADay,
		///<summary>A school screening keeps the birth date itself. Until its save takes it from the patient.</summary>
		Screening,
		///<summary>The placement of an account with the collection agency, where the program sends it itself.</summary>
		Collections,
		///<summary>To find the value in a message's text and mask it there. It is never shown.</summary>
		Masking,
	}

	///<summary>Each method throws ApiException when the API refuses or does not answer.</summary>
	public static class PatientRows {
		///<summary>Inside KeepWhole, for its own thread and what it starts.</summary>
		private static readonly AsyncLocal<int> _asyncLocalKeptWhole=new AsyncLocal<int>();

		///<summary>What Patients.GetLim gives.</summary>
		public static readonly IReadOnlyList<string> ColumnsLim=new[] { nameof(DbPatient.PatNum),nameof(DbPatient.LName),nameof(DbPatient.FName),nameof(DbPatient.MiddleI),nameof(DbPatient.Preferred),
			nameof(DbPatient.CreditType),nameof(DbPatient.Guarantor),nameof(DbPatient.HasIns),nameof(DbPatient.SSN),nameof(DbPatient.Birthdate),nameof(DbPatient.ClinicNum) };

		///<summary>Whether the plain readers of patients ask the API. Not inside PatientCalls.KeepDirect: a save that writes the tables itself works on the database's rows.</summary>
		public static bool IsOn() {
			return !PatientCalls.IsKeptDirect && !(_asyncLocalKeptWhole.Value>0 && IsSomethingHidden()) && ApiRouting.IsReadRouted(ApiArea.Patients);
		}

		#region What is hidden, and needed all the same
		///<summary>Whether the API hides anything of a patient from this user.</summary>
		private static bool IsSomethingHidden() {
			return !Security.IsAuthorized(EnumPermType.PatientDOBView,true) || !Security.IsAuthorized(EnumPermType.PatientSSNView,true);
		}

		///<summary>For a piece of work that reads its patients itself: until the result is disposed, the plain readers of patients ask the database, on this thread and in what it starts, when the API hides
		///something from this user. The values go where hiddenValuesFor says and nowhere else.</summary>
		public static IDisposable KeepWhole(HiddenValuesFor hiddenValuesFor) {
			_asyncLocalKeptWhole.Value++;
			return new KeptWhole();
		}

		private sealed class KeptWhole:IDisposable {
			private bool _isDisposed;

			public void Dispose() {
				if(!_isDisposed) {
					_isDisposed=true;
					_asyncLocalKeptWhole.Value--;
				}
			}
		}

		///<summary>The patient with what the user was not told, for what hiddenValuesFor says and never into a window. The same object when nothing is missing. A value that somebody typed stays.</summary>
		[return:System.Diagnostics.CodeAnalysis.NotNullIfNotNull("patient")]
		public static DbPatient? WithHiddenValues(DbPatient? patient,HiddenValuesFor hiddenValuesFor) {
			if(patient==null || (patient.IsBirthdateTold && !patient.IsSsnMasked)) {
				return patient;
			}
			DbPatient patientWhole;
			using(PatientCalls.KeepDirect()) {
				patientWhole=OpenPmsDentalBusiness.Patients.GetPat(patient.PatNum);
			}
			if(patientWhole==null) {//gone meanwhile
				return patient;
			}
			DbPatient patientCopy=patient.Copy();
			if(!patient.IsBirthdateTold) {
				PatientEditReads.TellBirthdate(patientCopy,patientWhole.Birthdate);
				patientCopy.AgeTold=null;
			}
			if(patient.IsSsnMasked) {
				patientCopy.SSN=patientWhole.SSN;
			}
			return patientCopy;
		}
		#endregion What is hidden, and needed all the same

		///<summary>Null when there is none.</summary>
		public static DbPatient? Get(long patNum) {
			return ApiRows.Get<DbPatient>(patNum);
		}

		///<summary>In the order of their numbers, each once. The API's list leaves deleted patients out unless they are asked for, and the database's does not: those that are missing are asked for once more.</summary>
		public static List<DbPatient> GetMany(IEnumerable<long> enumerablePatNums) {
			List<long> listPatNums=enumerablePatNums.Where(x => x>0).Distinct().ToList();
			List<DbPatient> listPatients=ApiRows.GetMany<DbPatient>(listPatNums);
			if(listPatients.Count==listPatNums.Count) {
				return listPatients;
			}
			HashSet<long> hashSetFound=listPatients.Select(x => x.PatNum).ToHashSet();
			List<DbPatient> listDeleted=ApiRows.List(new PatientFilter { PatNums=listPatNums.FindAll(x => !hashSetFound.Contains(x)),PatStatus=PatientStatus.Deleted });
			return listPatients.Concat(listDeleted.Where(x => hashSetFound.Add(x.PatNum))).OrderBy(x => x.PatNum).ToList();
		}

		///<summary>A row with these columns only, as a reader that asks the database for a few gives it. What was not told of them is not known in it either.</summary>
		public static DbPatient ToLim(DbPatient patient,IEnumerable<string> enumerableColumns) {
			DbPatient patientLim=new DbPatient();
			List<string> listNotKnown=new List<string>();
			foreach(string column in enumerableColumns) {
				FieldInfo fieldInfo=TableColumns.GetField(typeof(DbPatient),column)??throw new ArgumentException("patient has no column "+column+".",nameof(enumerableColumns));
				fieldInfo.SetValue(patientLim,fieldInfo.GetValue(patient));
				if(patient.IsColumnNotKnown(column)) {
					listNotKnown.Add(column);
				}
			}
			patientLim.SetColumnsNotKnown(listNotKnown.ToArray());
			return patientLim;
		}

		///<summary>The families of these patients, each once: the guarantor first, then by age. A number without a patient is passed over.</summary>
		public static List<DbFamily> GetFamilies(IReadOnlyCollection<long> collectionPatNums) {
			List<long> listPatNums=collectionPatNums.Where(x => x>0).Distinct().ToList();
			if(listPatNums.Count==1 && GetFamily(listPatNums[0]) is DbFamily family) {
				return new List<DbFamily> { family };
			}
			List<DbPatient> listPatientsAsked=GetMany(listPatNums);
			List<DbPatient> listPatients=ApiRows.List(new PatientFilter { Guarantors=listPatientsAsked.Select(x => x.Guarantor).Where(x => x>0).Distinct().ToList() });
			HashSet<long> hashSetPatNums=listPatients.Select(x => x.PatNum).ToHashSet();
			//A deleted patient is his own family, and in no list. By age as far as it is told; without it in the order of the numbers.
			return listPatients.Concat(listPatientsAsked.Where(x => hashSetPatNums.Add(x.PatNum))).OrderBy(x => x.PatNum!=x.Guarantor).ThenBy(x => x.IsBirthdateTold ? x.Birthdate : DateTime.MinValue)
				.ThenBy(x => x.PatNum).GroupBy(x => x.Guarantor).Select(x => new DbFamily(x.ToList())).ToList();
		}

		///<summary>One family in one question, in the API's order, which knows every age. Null when the API has none for this number: a deleted patient, or nobody.</summary>
		private static DbFamily? GetFamily(long patNum) {
			string operationId=ApiOperations.GetPatientFamily.OperationId;
			JsonObject jsonObject;
			try {
				jsonObject=SetupListCalls.GetSession().Send<JsonObject>(new ApiCall(ApiOperations.GetPatientFamily) { PathValues=SetupListCalls.Path("PatNum",patNum) }).Value!;
			}
			catch(ApiException ex) when(ex.Status==404 && ex.Code=="not_found") {
				return null;
			}
			List<DbPatient> listPatients=FamilyAnswers.ReadRows<DbPatient>(jsonObject["Members"],operationId);
			if(listPatients.All(x => x.PatNum!=patNum)) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,"the patient");
			}
			return new DbFamily(listPatients);
		}
	}
}
