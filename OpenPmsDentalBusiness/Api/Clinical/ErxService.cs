// The prescribing service with the clinical area's reads and saves through the OpenPMS API (docs/specs/api-chart-clinical.md, 4.18): either the server asks DoseSpot, or this computer
// does with credentials it is given for as long as the user is signed in.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>The credentials of the prescribing services as the API gave them, one answer for each service and clinic. In memory only: they are never written to a file, a log, an exception's text or a
	///cache of lists. Forgotten at log off, when another user signs in, and when the program links are read again. Thread-safe.</summary>
	public static class ErxKeys {
		public const string ServiceDoseSpot="DoseSpot";
		public const string ServiceNewCrop="NewCrop";
		private static readonly object _lock=new object();
		private static readonly Dictionary<string,ErxCredentials> _dictHeld=new Dictionary<string,ErxCredentials>(StringComparer.Ordinal);
		///<summary>What is off or not set up is not asked again for every patient.</summary>
		private static readonly Dictionary<string,ApiException> _dictRefused=new Dictionary<string,ApiException>(StringComparer.Ordinal);
		private static long _generation;

		///<summary>DoseSpot's for this clinic, none of another clinic. Throws ApiException, with code by_server when the server asks DoseSpot itself.</summary>
		public static ErxCredentials GetDoseSpot(long clinicNum) {
			return Get(ServiceDoseSpot,clinicNum);
		}

		///<summary>NewCrop's, one set for the practice. Throws ApiException.</summary>
		public static ErxCredentials GetNewCrop() {
			return Get(ServiceNewCrop,0);
		}

		///<summary>The held answer that this clinic ID and key are of, null when it was forgotten meanwhile. Asks nothing.</summary>
		public static ErxCredentials? FindDoseSpot(string clinicId,string clinicKey) {
			lock(_lock) {
				return _dictHeld.Values.FirstOrDefault(x => x.Service==ServiceDoseSpot && (x.ClinicId??"").Trim()==(clinicId??"").Trim() && (x.ClinicKey??"").Trim()==(clinicKey??"").Trim());
			}
		}

		///<summary>Asks nothing and never throws. An answer that is on its way is not kept.</summary>
		public static void Forget() {
			bool isAnyHeld;
			lock(_lock) {
				isAnyHeld=_dictHeld.Count>0;
				_dictHeld.Clear();
				_dictRefused.Clear();
				_generation++;
			}
			if(isAnyHeld) {
				DoseSpotApiClient.Default.ResetAll();//the tokens that were got with them
			}
		}

		private static ErxCredentials Get(string service,long clinicNum) {
			string name=service+"|"+clinicNum+"|"+(Security.CurUser?.UserNum??0);
			long generation;
			lock(_lock) {
				if(_dictHeld.TryGetValue(name,out ErxCredentials? erxCredentialsHeld)) {
					return erxCredentialsHeld;
				}
				if(_dictRefused.TryGetValue(name,out ApiException? apiExceptionRefused)) {
					throw apiExceptionRefused;
				}
				generation=_generation;
			}
			try {
				ErxCredentials erxCredentials=ClinicalCalls.GetSession().Send<ErxCredentials>(new ApiCall(ApiOperations.ShowErxCredentials) {
					Body=new ShowErxCredentialsRequest { Service=service,ClinicNum=clinicNum },IsAnswerSecret=true }).Value!;
				lock(_lock) {
					if(generation==_generation) {
						_dictHeld[name]=erxCredentials;
					}
				}
				return erxCredentials;
			}
			catch(ApiException ex) when(ex.Code==ErxServer.CodeOff || ex.Code==ErxServer.CodeNotConfigured) {
				lock(_lock) {
					if(generation==_generation) {
						_dictRefused[name]=ex;
					}
				}
				throw;
			}
		}
	}

	///<summary>The server's own way to DoseSpot, which the practice turns on in eRx Setup. Every call throws ApiException; GetText has what staff read.</summary>
	public static class ErxServer {
		///<summary>The eRx link's setting: 1 when the server asks DoseSpot.</summary>
		public const string PropThroughService="DoseSpot Through Service";
		public const string CodeNotByServer="not_by_server";
		public const string CodeByServer="by_server";
		public const string CodeOff="erx_off";
		public const string CodeNotConfigured="not_configured";
		public const string PagePatient="Patient";
		public const string PageRefillsErrors="RefillsErrors";
		///<summary>The server waits for DoseSpot, which may take several calls.</summary>
		private static readonly TimeSpan _timeout=TimeSpan.FromSeconds(90);

		///<summary>The refusals whose detail says why, in words for staff.</summary>
		private static readonly HashSet<string> _hashSetCodes=new HashSet<string>(StringComparer.Ordinal) { CodeOff,CodeNotConfigured,"no_erx_user","no_prescriber_user","several_prescriber_users",
			"erx_incomplete","erx_refused","erx_unreachable","erx_busy","registered","no_registered_clinic" };
		private static readonly ApiOperation[] _arrayOperations=new[] { ApiOperations.ShowErxCredentials,ApiOperations.RefreshErx,ApiOperations.OpenErxPage,ApiOperations.ShareErxMedicationHistory,
			ApiOperations.TestErxClinic,ApiOperations.RegisterErxClinic };

		public static IReadOnlyList<ApiOperation> Operations => _arrayOperations;

		#region Which way
		///<summary>READS-CLINICAL: once the area is read through the API too, the server asks DoseSpot whatever the setting says: this computer has nothing of its own left to do it with.</summary>
		public static bool IsAlwaysByServer() {
			return ClinicalCalls.IsOn() && ApiRouting.IsReadInThisBuild(ApiArea.Clinical);
		}

		///<summary>Whether the server asks DoseSpot, as this computer knows the setting.</summary>
		public static bool IsByServer() {
			return IsAlwaysByServer() || ClinicalCalls.IsOn() && ProgramProperties.GetValOrDefault(DoseSpotConfig.GetProgramNum(),PropThroughService,0)=="1";
		}

		///<summary>Whether this user may be given the credentials, which this computer needs to ask a prescribing service itself. True as long as it reads them from the database. mayCreateRx: whether the user has Rx Create.</summary>
		public static bool MayAskByItself(bool mayCreateRx) {
			return mayCreateRx || !ClinicalCalls.IsOn();
		}

		///<summary>Carries out the one of the two that the setting asks for; when the API says that the setting was changed since this computer read it, the other one. Each is refused before it did
		///anything.</summary>
		public static void Run(Action actionByServer,Action actionByProgram) {
			if(IsAlwaysByServer()) {
				actionByServer();
				return;
			}
			bool isByServer=IsByServer();
			try {
				(isByServer ? actionByServer : actionByProgram)();
			}
			catch(ApiException ex) when(ex.Code==(isByServer ? CodeNotByServer : CodeByServer)) {
				ErxKeys.Forget();
				(isByServer ? actionByProgram : actionByServer)();
			}
		}

		///<summary>Whether the refusal is one that Run answers by going the other way: who catches everything lets it pass.</summary>
		public static bool IsOtherWay(Exception ex) {
			return !IsAlwaysByServer() && ex is ApiException apiException && (apiException.Code==CodeNotByServer || apiException.Code==CodeByServer);
		}
		#endregion Which way

		#region Calls
		///<summary>What is due at DoseSpot for the user and the patient; isForced: the counts and prescriptions whatever the time.</summary>
		public static ErxRefreshed Refresh(long patNum,long clinicNumUser,bool isForced) {
			return Send<ErxRefreshed>(new ApiCall(ApiOperations.RefreshErx) { Body=new RefreshErxRequest { PatNum=patNum,ClinicNum=clinicNumUser,IsForced=isForced } }).Value!;
		}

		///<summary>The address of DoseSpot's page, signed in, to be opened at once and once and written nowhere. provNum: whom an employee acts for, 0 for none.</summary>
		public static string OpenPage(long patNum,long clinicNumUser,string page,long provNum) {
			string url=Send<ErxPageAddress>(new ApiCall(ApiOperations.OpenErxPage) { IsAnswerSecret=true,
				Body=new OpenErxPageRequest { PatNum=patNum,ClinicNum=clinicNumUser,Page=page,ProvNum=ClinicalCalls.ToKey(provNum) } }).Value!.Url;
			if(!DoseSpotConfig.IsAddress(url)) {
				throw new ApiException(ApiOperations.OpenErxPage.OperationId,0,"","",Lans.g("DoseSpot","The DoseSpot address was refused."));
			}
			return url;
		}

		///<summary>DoseSpot may share the medication history of this patient, who is stored already as they are to be known there.</summary>
		public static void ShareHistory(long patNum,long clinicNumUser) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.ShareErxMedicationHistory) { Body=new ShareErxMedicationHistoryRequest { PatNum=patNum,ClinicNum=clinicNumUser } });
		}

		///<summary>Whether DoseSpot takes what eRx Setup shows for the clinic; reason: why not. Nothing is stored.</summary>
		public static bool TestClinic(TestErxClinicRequest testErxClinicRequest,out string reason) {
			ErxClinicTested erxClinicTested=Send<ErxClinicTested>(new ApiCall(ApiOperations.TestErxClinic) { Body=testErxClinicRequest }).Value!;
			reason=ApiTransport.CleanText(erxClinicTested.Reason,1000);
			return erxClinicTested.IsAccepted;
		}

		///<summary>What to send for a test: only what is not as it is stored. The API sends no stored key to another environment, so both keys go with one that was changed.</summary>
		public static TestErxClinicRequest MakeTest(long clinicNum,DoseSpotCredentials shown,DoseSpotEnvironment doseSpotEnvironmentShown,DoseSpotCredentials stored,
			DoseSpotEnvironment doseSpotEnvironmentStored)
		{
			bool isOtherEnvironment=doseSpotEnvironmentShown!=doseSpotEnvironmentStored;
			return new TestErxClinicRequest { ClinicNum=clinicNum,Environment=isOtherEnvironment ? doseSpotEnvironmentShown.ToString() : null,
				SubscriptionKey=isOtherEnvironment || shown.SubscriptionKey!=stored.SubscriptionKey ? shown.SubscriptionKey : null,
				ClinicId=shown.ClinicId!=stored.ClinicId ? shown.ClinicId : null,
				ClinicKey=isOtherEnvironment || shown.ClinicKey!=stored.ClinicKey ? shown.ClinicKey : null };
		}

		///<summary>DoseSpot makes this clinic known and its ID and key are stored. Sent once: when no answer comes, staff look at DoseSpot before they try again.</summary>
		public static void RegisterClinic(long clinicNum) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.RegisterErxClinic) { IsRetryAllowed=false,Body=new RegisterErxClinicRequest { ClinicNum=clinicNum } });
		}

		///<summary>Not by ClinicalCalls.Save, which keeps the body of a save without an answer: a key is kept nowhere.</summary>
		private static ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			apiCall.Timeout=_timeout;
			return ClinicalCalls.GetSession().Send<T>(apiCall);
		}
		#endregion Calls

		#region What staff see
		///<summary>Whether the detail of this refusal is for staff (ApiTransport).</summary>
		public static bool IsDetailForUser(string operationId,string code) {
			return _hashSetCodes.Contains(code) && _arrayOperations.Any(x => x.OperationId==operationId);
		}

		///<summary>The refusal in words for staff: why, and what is missing.</summary>
		public static string GetText(ApiException apiException) {
			List<string> listTexts=new List<string> { apiException.UserDetail!="" ? apiException.UserDetail : apiException.Message };
			listTexts.AddRange(apiException.FieldErrors.Select(x => x.Message).Where(x => !string.IsNullOrWhiteSpace(x)));
			return string.Join("\r\n",listTexts.Distinct(StringComparer.Ordinal));
		}

		///<summary>Whether something went wrong that the eRx button shows in red. The other answers are no trouble: asked a short while ago, not set up, not allowed for this user, a pause.</summary>
		public static bool IsRed(ErxRefreshed erxRefreshed) {
			return new[] { erxRefreshed.CountsStatus,erxRefreshed.PatientStatus }.Any(x => x=="Incomplete" || x=="Rejected" || x=="Unreachable" || x=="Failed");
		}

		///<summary>The new prescriptions, as the automations of a new prescription take them. A medication the patient reported has no prescription; only whether it is controlled is known of it.</summary>
		public static List<RxPat> GetNew(long patNum,ErxRefreshed erxRefreshed,Func<List<long>,List<RxPat>> funcReadRxPats) {
			List<ErxSyncedNewItem> listErxSyncedNewItems=erxRefreshed.Prescriptions?.New??new List<ErxSyncedNewItem>();
			List<long> listRxNums=listErxSyncedNewItems.Where(x => x.RxNum!=null).Select(x => x.RxNum!.Value).ToList();
			List<RxPat> listRxPats=listRxNums.Count==0 ? new List<RxPat>() : funcReadRxPats(listRxNums);
			listRxPats.AddRange(listErxSyncedNewItems.Where(x => x.RxNum==null).Select(x => new RxPat { PatNum=patNum,IsControlled=x.IsControlled??false }));
			return listRxPats;
		}
		#endregion What staff see
	}
}
