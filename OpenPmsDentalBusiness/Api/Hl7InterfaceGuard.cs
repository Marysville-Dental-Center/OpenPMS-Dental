// HL7-GUARD (docs/specs/api-hl7.md, section 5, step 1): the program's HL7 messages (the HL7 Windows service, HL7 Defs, eClinicalWorks) against the areas
// that are saved through the OpenPMS API. The service and its readers write the practice database themselves, so they stop once this build saves what they
// write through the API; the API then exchanges the messages itself, when it lists the feature for them. Without such an area in the build nothing here
// asks the API or the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The ways this program exchanges HL7 messages, each served by the API with a feature of its own (docs/specs/api-hl7.md, section 5, steps 4 to 6).</summary>
	public enum Hl7Exchange {
		///<summary>An enabled HL7 definition other than the medical labs' one.</summary>
		Definition,
		///<summary>eClinicalWorks enabled without a definition: the older formats (HL7old).</summary>
		EcwOlder,
		///<summary>The enabled medical lab definition.</summary>
		MedLab,
	}

	///<summary>Whether HL7 messages can be exchanged in this build, and why not, in words for staff.</summary>
	public static class Hl7InterfaceGuard {
		public const string ResourcePath="/hl7msgs";
		///<summary>The program's exit code when an update stops because the practice exchanges HL7 messages (after PatientEmailRule.EXIT_CODE_SHARED_EMAILS).</summary>
		public const int EXIT_CODE_UPDATE=178;
		private static readonly TimeSpan _timeoutBeforeSignIn=TimeSpan.FromSeconds(10);
		///<summary>getCapabilities by this computer's certificate alone, for an update, when nobody is signed in yet. An API that lists a feature of Hl7Exchange
		///answers it so (docs/specs/api-hl7.md, 5.1); an earlier one refuses it with 401.</summary>
		private static readonly ApiOperation _apiOperationCapabilities=new ApiOperation(ApiOperations.GetCapabilities.OperationId,ApiOperations.GetCapabilities.Method,
			ApiOperations.GetCapabilities.PathTemplate,ApiOperations.GetCapabilities.Since,needsToken:false,takesIdempotencyKey:false,requiresIfMatch:false,permission:"",
			typeRequest:null,typeResponse:typeof(SystemCapabilities));

		///<summary>The feature on ResourcePath with which the API says that it exchanges these messages.</summary>
		public static string GetFeature(Hl7Exchange hl7Exchange) {
			switch(hl7Exchange) {
				case Hl7Exchange.Definition:
					return "Hl7Interface";
				case Hl7Exchange.EcwOlder:
					return "Hl7EcwOlder";
				case Hl7Exchange.MedLab:
					return "Hl7MedLab";
				default:
					throw new ArgumentOutOfRangeException(nameof(hl7Exchange),hl7Exchange,"An exchange without its feature.");
			}
		}

		///<summary>Which messages the HL7 service writes the area's tables for (docs/specs/api-hl7.md, 2.2). Every area is named here, so a new one is decided:
		///the lab results' tables are no area yet, and theirs is MedLab's.</summary>
		public static IReadOnlyList<Hl7Exchange> GetWriters(ApiArea apiArea) {
			switch(apiArea) {
				case ApiArea.SetupLists://hl7msg and hl7def, with the older setup's properties of eClinicalWorks
				case ApiArea.Patients:
				case ApiArea.Appointments:
				case ApiArea.Security://a provider of an older eClinicalWorks interface, and one that a definition's message names by eClinicalWorks' number
				case ApiArea.Procedures://PR1, and the procedures of a plan's amounts per visit of a new appointment
				case ApiArea.Claims://their estimates
					return new[] { Hl7Exchange.Definition,Hl7Exchange.EcwOlder };
				case ApiArea.Clinical:
					return new[] { Hl7Exchange.Definition };
				case ApiArea.Images://the PDFs of lab results
					return new[] { Hl7Exchange.MedLab };
				case ApiArea.Maintenance:
				case ApiArea.Email:
				case ApiArea.CommOptOut:
				case ApiArea.Recalls:
				case ApiArea.Statements:
				case ApiArea.PatientMerge:
				case ApiArea.InsuranceSetup:
				case ApiArea.TreatmentPlans:
				case ApiArea.Preferences://no message changes a preference
				case ApiArea.Ledger://no message makes a payment, an adjustment or a plan
				case ApiArea.TasksCommlog://no message makes a task, a commlog, an alert or a staff message; an older call-back alert of an appointment stays when it cannot be deleted (AlertItems.DeleteFor)
				case ApiArea.TimeClock:
				case ApiArea.Supplies:
				case ApiArea.Accounting:
				case ApiArea.ReferenceData://nothing is saved by it
				case ApiArea.Reports://nor by a report
					return Array.Empty<Hl7Exchange>();
				default:
					throw new ArgumentOutOfRangeException(nameof(apiArea),apiArea,"An area without its HL7 messages.");
			}
		}

		///<summary>The areas these messages write that this build saves through the API; empty in a build without one, and then nothing changes for HL7.</summary>
		public static List<ApiArea> GetAreasMoved(Hl7Exchange hl7Exchange) {
			return Enum.GetValues<ApiArea>().Where(x => IsInThisBuild(x) && GetWriters(x).Contains(hl7Exchange)).ToList();
		}

		private static bool IsInThisBuild(ApiArea apiArea) {
			return ApiRouting.FuncIsRoutedOverride!=null ? ApiRouting.FuncIsRoutedOverride(apiArea) : ApiRouting.AreasInThisBuild.Contains(apiArea);
		}

		#region The HL7 service
		///<summary>Why the HL7 service must not run in this build, for the Windows log; "" when it may. It has nobody signed in, and it would be a second writer, so it
		///stops whether the API exchanges the messages by now or not.</summary>
		public static string GetReasonServiceStops() {
			List<ApiArea> listAreas=GetAreasMoved(Hl7Exchange.Definition).Union(GetAreasMoved(Hl7Exchange.EcwOlder)).Union(GetAreasMoved(Hl7Exchange.MedLab)).ToList();
			if(listAreas.Count==0) {
				return "";
			}
			return "The HL7 service does not run with this version: "+JoinAreas(listAreas)+" are saved through the OpenPMS API, and this service writes the database itself. "
				+"No message was taken or sent; the files, the connections and the messages waiting to be sent are as they were. The OpenPMS API exchanges the messages "
				+"itself once it lists the feature "+GetFeature(Hl7Exchange.Definition)+".";
		}

		///<summary>First in the readers of a message: they write the database, so with such an area in this build they stop before the first row.</summary>
		public static void CheckMayWrite(Hl7Exchange hl7Exchange) {
			List<ApiArea> listAreas=GetAreasMoved(hl7Exchange);
			if(listAreas.Count>0) {
				throw new InvalidOperationException("The HL7 message was not taken: "+JoinAreas(listAreas)+" are saved through the OpenPMS API, and this reader writes the "
					+"database itself.");
			}
		}
		#endregion The HL7 service

		#region Setup and update
		///<summary>Why a definition, or eClinicalWorks without one, cannot be turned on now, for staff; "" when it can. Asks the API only in a build with an area these
		///messages write.</summary>
		public static string GetReasonNotToEnable(Hl7Exchange hl7Exchange) {
			return GetReasonNotToEnable(hl7Exchange,ApiConnection.GetCapabilitiesOpening);
		}

		///<summary>With its input, for the tests: funcGetCapabilities throws ApiException, or returns null, when the API does not say what it serves.</summary>
		public static string GetReasonNotToEnable(Hl7Exchange hl7Exchange,Func<SystemCapabilities?> funcGetCapabilities) {
			List<ApiArea> listAreas=GetAreasMoved(hl7Exchange);
			string problem=listAreas.Count==0 ? "" : GetProblem(new[] { hl7Exchange },funcGetCapabilities);
			if(problem=="") {
				return "";
			}
			return "This cannot be turned on. This version saves "+JoinAreas(listAreas)+" through the OpenPMS API, so the messages with the other program must go through it too. "
				+problem;
		}

		///<summary>Why this version cannot be installed at this practice, for whoever updates; "" when it can: always at a practice without HL7 messages, whose API is not
		///asked. Asked with nobody signed in. isAfterSteps: the database has this release's steps already, so the version before is no way out any more; false before they run, when nothing is changed yet.</summary>
		public static string GetReasonNotToUpdate(bool isAfterSteps) {
			return GetReasonNotToUpdate(isAfterSteps,GetEnabled,ReadCapabilitiesBeforeSignIn);
		}

		///<summary>With its inputs, for the tests: funcGetEnabled reads the practice's setup, funcGetCapabilities as in GetReasonNotToEnable.</summary>
		public static string GetReasonNotToUpdate(bool isAfterSteps,Func<List<Hl7Exchange>> funcGetEnabled,Func<SystemCapabilities?> funcGetCapabilities) {
			return GetReason(isAfterSteps ? "This version was not published." : "This version is not installed yet, and nothing was changed.",
				isAfterSteps ? ReleaseCombinations.TextAfterSteps : "Keep working with the version you had until then.",funcGetEnabled,funcGetCapabilities);
		}

		///<summary>Why a copy of this practice's Open Dental database can't be adopted by this version; "" when it can. Asked before the copy is changed (Adoption.Preflight): the program would say it only at its first
		///start, with the evening's work done.</summary>
		public static string GetReasonNotToAdopt() {
			return GetReasonNotToAdopt(GetEnabled,ReadCapabilitiesBeforeSignIn);
		}

		///<summary>With its inputs, for the tests, as GetReasonNotToUpdate.</summary>
		public static string GetReasonNotToAdopt(Func<List<Hl7Exchange>> funcGetEnabled,Func<SystemCapabilities?> funcGetCapabilities) {
			return GetReason("This copy can't be adopted yet, and nothing was changed.","Until then the practice stays with Open Dental.",funcGetEnabled,funcGetCapabilities);
		}

		///<summary>textBefore: what did not happen; textAfter: what the practice does until then.</summary>
		private static string GetReason(string textBefore,string textAfter,Func<List<Hl7Exchange>> funcGetEnabled,Func<SystemCapabilities?> funcGetCapabilities) {
			if(!Enum.GetValues<Hl7Exchange>().Any(x => GetAreasMoved(x).Count>0)) {
				return "";
			}
			List<Hl7Exchange> listExchanges=funcGetEnabled().FindAll(x => GetAreasMoved(x).Count>0);
			string problem=listExchanges.Count==0 ? "" : GetProblem(listExchanges,funcGetCapabilities);
			if(problem=="") {
				return "";
			}
			return textBefore+" This practice exchanges messages with another program (HL7), and this version saves "
				+JoinAreas(listExchanges.SelectMany(GetAreasMoved).Distinct().ToList())+" through the OpenPMS API, so those messages must go through it too. "+problem
				+" "+textAfter;
		}

		///<summary>What the practice exchanges, read from the database now: the update asks before the caches of this version are read. Without a database it is asked once the lists are here, which have it.</summary>
		public static List<Hl7Exchange> GetEnabled() {
			List<Hl7Exchange> listExchanges=new List<Hl7Exchange>();
			if(HL7Defs.IsExistingHL7Enabled(0,isMedLabHL7:false)) {
				listExchanges.Add(Hl7Exchange.Definition);
			}
			else if(StartWithoutDatabase.IsOn ? Programs.IsEnabled(ProgramName.eClinicalWorks) : Programs.IsEnabledNoCache(ProgramName.eClinicalWorks)) {
				listExchanges.Add(Hl7Exchange.EcwOlder);
			}
			if(HL7Defs.IsExistingHL7Enabled(0,isMedLabHL7:true)) {
				listExchanges.Add(Hl7Exchange.MedLab);
			}
			return listExchanges;
		}

		///<summary>What is missing at the API for these messages, as a sentence for staff, or "" when it exchanges them all. That it cannot be asked is a problem too:
		///nothing is turned on or installed on a guess.</summary>
		private static string GetProblem(IReadOnlyCollection<Hl7Exchange> listExchanges,Func<SystemCapabilities?> funcGetCapabilities) {
			SystemCapabilities? systemCapabilities;
			string reason="";
			try {
				systemCapabilities=funcGetCapabilities();
			}
			catch(ApiException ex) {
				ApiLog.Write("HL7: what the API serves could not be read: "+ex.ToLogLine());
				systemCapabilities=null;
				reason=" ("+ex.Message.TrimEnd('.')+")";
			}
			if(systemCapabilities==null) {
				return "The OpenPMS API could not be asked whether it exchanges them"+reason+". Ask the administrator to check it, then try again.";
			}
			if(listExchanges.All(x => ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,GetFeature(x)))) {
				return "";
			}
			return "The OpenPMS API of this practice does not exchange them yet. Ask the administrator to update it once a version that does is out.";
		}

		private static SystemCapabilities? ReadCapabilitiesBeforeSignIn() {
			ApiAddress apiAddress=ApiConnection.GetAddress()??throw new ApiConfigurationException("no address of it is set on this computer");
			using ApiTransport apiTransport=ApiHttp.CreateTransportForThisComputer(apiAddress,TimeProvider.System);
			return ReadCapabilitiesBeforeSignIn(apiTransport);
		}

		///<summary>What the API serves, asked with this computer's certificate alone. An API that wants a sign-in for it is one from before these features: it serves none.
		///</summary>
		public static SystemCapabilities? ReadCapabilitiesBeforeSignIn(ApiTransport apiTransport) {
			try {
				return apiTransport.Send<SystemCapabilities>(new ApiCall(_apiOperationCapabilities) { Timeout=_timeoutBeforeSignIn }).Value;
			}
			catch(ApiException ex) when(ex.Status==401) {
				return new SystemCapabilities();
			}
		}

		private static string JoinAreas(List<ApiArea> listAreas) {
			List<string> listTexts=listAreas.Select(ApiRouting.GetAreaText).ToList();
			return listTexts.Count==1 ? listTexts[0] : string.Join(", ",listTexts.Take(listTexts.Count-1))+" and "+listTexts.Last();
		}
		#endregion Setup and update
	}
}
