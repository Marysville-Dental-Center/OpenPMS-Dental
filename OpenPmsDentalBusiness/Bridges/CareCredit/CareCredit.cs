// CareCredit (Synchrony) patient financing: what the program reads itself (merchant numbers, the stored results, the location rule, the hosted-page
// host). OS-VENDOR (docs/specs/od-service-jobs-api.md, section 5; owner 2026-12-12, "CareCredit's whole Synchrony connection in the OpenPMS API"):
// every call to Synchrony and every write of carecreditwebresponse is the OpenPMS API's (openCareCreditPage, pullbackCareCreditResponse and the
// CareCreditResults and CareCreditQuickScreen jobs); the program's client, its jobs and its pollers moved there.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CodeBase;

namespace OpenPmsDentalBusiness.Bridges {
	///<summary>CareCredit's reads. Nothing here contacts Synchrony or writes a CareCredit row. Opening windows (ShowPage) lives in OpenPmsDental's
	///CareCreditL, which asks the OpenPMS API for every page.</summary>
	public static class CareCredit {
		#region Dependencies (tests replace these)
		///<summary>The saved connection settings (the hosted-page host).</summary>
		public static Func<CareCreditConfig> FuncGetConfig=CareCreditSettings.Load;
		///<summary>True while the CareCredit program link is enabled.</summary>
		public static Func<bool> FuncIsEnabled=() => Programs.IsEnabled(ProgramName.CareCredit);

		///<summary>Puts the production dependencies back.</summary>
		public static void ResetDependencies() {
			FuncGetConfig=CareCreditSettings.Load;
			FuncIsEnabled=() => Programs.IsEnabled(ProgramName.CareCredit);
		}
		#endregion Dependencies (tests replace these)

		///<summary>Message shown when the integration can't be used yet.</summary>
		public const string NOT_CONFIGURED_MESSAGE="CareCredit is not configured. Open Setup > Program Links > CareCredit.";

		#region Merchant numbers
		///<summary>True when clinics are on and merchant numbers are kept per provider.</summary>
		public static bool IsMerchantNumberByProv {
			get {
				if(!PrefC.HasClinicsEnabled) {
					return false;
				}
				return PIn.Bool(CareCreditSettings.GetPracticeValue(ProgramProperties.PropertyDescs.CareCredit.CareCreditIsMerchantNumberByProv));
			}
		}

		///<summary>The merchant number to use. By provider: the provider's row for the clinic, else (missing or blank) the provider's default row.
		///Otherwise: the clinic's row, else (missing or blank) the practice row; with clinics off, the practice row. Throws ODException when it is
		///missing, closed or not 16 digits; the message names the provider or clinic.</summary>
		public static string GetMerchantNumber(long clinicNum,long provNum,bool isProvOverride) {
			Meth.NoCheckMiddleTierRole();
			if(!isProvOverride) {
				return GetMerchantNumberNotOfProv(clinicNum,provNum);
			}
			string merchantNum=GetMerchantNumberByProv(provNum,clinicNum);
			ThrowIfNotUsable(GetState(merchantNum),clinicNum,provNum,isProvOverride:true);
			return merchantNum;
		}

		private static string GetMerchantNumberNotOfProv(long clinicNum,long provNum) {
			if(!PrefC.HasClinicsEnabled) {
				clinicNum=0;//A clinic row left from when clinics were on is not used.
			}
			string merchantNum=GetMerchantNumberByClinic(clinicNum);
			ThrowIfNotUsable(GetState(merchantNum),clinicNum,provNum,isProvOverride:false);
			return merchantNum;
		}

		///<summary>Throws what GetMerchantNumber throws, for a window that only has to know whether there is a number to use: the OpenPMS API opens the page and works the number out itself.
		///READS-SETUP: through the API the program sees no provider's number, only whether it can be used.</summary>
		public static void CheckMerchantNumber(long clinicNum,long provNum,bool isProvOverride) {
			Meth.NoCheckMiddleTierRole();
			if(!isProvOverride) {
				GetMerchantNumberNotOfProv(clinicNum,provNum);
				return;
			}
			ThrowIfNotUsable(GetMerchantStateByProv(provNum,clinicNum),clinicNum,provNum,isProvOverride:true);
		}

		private static void ThrowIfNotUsable(CareCreditMerchantState careCreditMerchantState,long clinicNum,long provNum,bool isProvOverride) {
			if(careCreditMerchantState==CareCreditMerchantState.Usable) {
				return;
			}
			string owner;
			if(isProvOverride) {
				owner=Lans.g("CareCredit","Provider")+" '"+Providers.GetAbbr(provNum)+"'";
			}
			else {
				owner=(clinicNum==0) ? Lans.g("CareCredit","The practice") : Lans.g("CareCredit","Clinic")+" '"+Clinics.GetAbbr(clinicNum)+"'";
			}
			if(careCreditMerchantState==CareCreditMerchantState.None) {
				throw new ODException(owner+" "+Lans.g("CareCredit","does not have a CareCredit merchant number."));
			}
			if(careCreditMerchantState==CareCreditMerchantState.Closed) {
				throw new ODException(owner+" "+Lans.g("CareCredit","has a closed CareCredit merchant number. Enter a new one in CareCredit Setup."));
			}
			throw new ODException(owner+" "+Lans.g("CareCredit","has a CareCredit merchant number that is not a valid 16-digit number."));
		}

		///<summary>What a merchant number is good for.</summary>
		public static CareCreditMerchantState GetState(string merchantNum) {
			if(string.IsNullOrWhiteSpace(merchantNum)) {
				return CareCreditMerchantState.None;
			}
			if(IsMerchantNumClosed(merchantNum)) {
				return CareCreditMerchantState.Closed;
			}
			return IsMerchantNumValid(merchantNum,allowClosedMerchant:false) ? CareCreditMerchantState.Usable : CareCreditMerchantState.Invalid;
		}

		///<summary>What the number of GetMerchantNumberByProv is good for.</summary>
		public static CareCreditMerchantState GetMerchantStateByProv(long provNum,long clinicNum) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Security)) {//READS-SETUP
				return Api.SetupLists.CareCreditMerchants.GetState(provNum,clinicNum);
			}
			return GetState(GetMerchantNumberByProv(provNum,clinicNum));
		}

		///<summary>The provider's merchant number for the clinic (providerclinic row), else the provider's default (ClinicNum 0). A row for the clinic
		///that exists for another reason (DEA number, state licence) but has no merchant number doesn't hide the default. "" if neither is set.</summary>
		public static string GetMerchantNumberByProv(long provNum,long clinicNum) {
			Meth.NoCheckMiddleTierRole();
			List<ProviderClinic> listProviderClinics=ProviderClinics.GetCareCreditRows();
			ProviderClinic providerClinic=ProviderClinics.GetFromList(provNum,clinicNum,listProviderClinics);
			string merchantNum=(providerClinic?.CareCreditMerchantId??"").Trim();
			if(merchantNum=="" && clinicNum!=0) {
				providerClinic=ProviderClinics.GetFromList(provNum,0,listProviderClinics);
				merchantNum=(providerClinic?.CareCreditMerchantId??"").Trim();
			}
			return merchantNum;
		}

		///<summary>The clinic's merchant number, else the practice's (ClinicNum 0). "" if neither is set.</summary>
		public static string GetMerchantNumberByClinic(long clinicNum) {
			Meth.NoCheckMiddleTierRole();
			long programNum=CareCreditSettings.GetProgramNum();
			if(programNum==0) {
				return "";
			}
			string desc=ProgramProperties.PropertyDescs.CareCredit.CareCreditMerchantNumber;
			List<ProgramProperty> listProgramProperties=ProgramProperties.GetWhere(x => x.ProgramNum==programNum && x.PropertyDesc==desc);
			string merchantNum=(listProgramProperties.FirstOrDefault(x => x.ClinicNum==clinicNum)?.PropertyValue??"").Trim();
			if(merchantNum=="" && clinicNum!=0) {
				merchantNum=(listProgramProperties.FirstOrDefault(x => x.ClinicNum==0)?.PropertyValue??"").Trim();
			}
			return merchantNum;
		}

		///<summary>Every distinct merchant number in the program properties and providerclinic rows, closed ones included.</summary>
		public static List<string> GetMerchantNumsAll() {
			Meth.NoCheckMiddleTierRole();
			List<string> listMerchantNums=new List<string>();
			long programNum=CareCreditSettings.GetProgramNum();
			if(programNum!=0) {
				listMerchantNums.AddRange(ProgramProperties.GetWhere(x => x.ProgramNum==programNum
					&& x.PropertyDesc==ProgramProperties.PropertyDescs.CareCredit.CareCreditMerchantNumber)
					.Select(x => (x.PropertyValue??"").Trim()));
			}
			listMerchantNums.AddRange(ProviderClinics.GetCareCreditMerchantNums().Select(x => (x??"").Trim()));
			return listMerchantNums.Where(x => x!="").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		}

		///<summary>A closed merchant number starts with 'x'.</summary>
		public static bool IsMerchantNumClosed(string merchantNum) {
			string num=(merchantNum??"").Trim();
			return num.Length>0 && (num[0]=='x' || num[0]=='X');
		}

		///<summary>True if merchantNum is closed, or listMerchantNumsAll holds its closed form ("x"+number).</summary>
		public static bool IsMerchantNumClosed(string merchantNum,List<string> listMerchantNumsAll) {
			if(IsMerchantNumClosed(merchantNum)) {
				return true;
			}
			string num=(merchantNum??"").Trim();
			if(num=="" || listMerchantNumsAll==null) {
				return false;
			}
			return listMerchantNumsAll.Any(x => string.Equals((x??"").Trim(),"x"+num,StringComparison.OrdinalIgnoreCase));
		}

		///<summary>16 digits; with allowClosedMerchant, an 'x' in front is also accepted.</summary>
		public static bool IsMerchantNumValid(string merchantNum,bool allowClosedMerchant) {
			string num=(merchantNum??"").Trim();
			if(allowClosedMerchant && IsMerchantNumClosed(num)) {
				num=num.Substring(1);
			}
			return num.Length==16 && num.All(x => x>='0' && x<='9');
		}
		#endregion Merchant numbers

		#region Hosted pages
		///<summary>True if url may be shown as a CareCredit hosted page (the configured hosted-page host, HTTPS, never an Open Dental host).</summary>
		public static bool IsHostedPageUrl(string url) {
			try {
				return FuncGetConfig().IsHostedPageUrl(url);
			}
			catch(Exception ex) {
				ex.DoNothing();
				return false;
			}
		}
		#endregion Hosted pages

		#region Stored results
		///<summary>A short payment note from the stored pullback: transaction type, reference ID, promotion and amount.</summary>
		public static string GetFormattedNote(CareCreditWebResponse careCreditWebResponse) {
			if(careCreditWebResponse==null) {
				return "";
			}
			CareCreditPullbackResult result=CareCreditJson.ReadPullback(careCreditWebResponse.LastResponseStr,isQuickScreen:false);
			CareCreditTransType transType=(careCreditWebResponse.TransType!=CareCreditTransType.None) ? careCreditWebResponse.TransType : result.TransType;
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.Append("CareCredit");
			if(transType!=CareCreditTransType.None) {
				stringBuilder.Append(" "+transType.GetDescription());
			}
			string refNumber=string.IsNullOrWhiteSpace(careCreditWebResponse.RefNumber) ? result.ReferenceId : careCreditWebResponse.RefNumber;
			if(!string.IsNullOrWhiteSpace(refNumber)) {
				stringBuilder.Append(" - Ref ID: "+refNumber.Trim());
			}
			if(result.PromoCode!="") {
				stringBuilder.Append(" - Promotion: "+result.PromoCode);
			}
			double amount=(careCreditWebResponse.Amount>0) ? careCreditWebResponse.Amount : result.Amount;
			if(amount>0) {
				stringBuilder.Append(" - Amount: "+amount.ToStringNetFx("c"));
			}
			return stringBuilder.ToString();
		}

		///<summary>The merchant fee from the stored pullback, as a positive number. FormRpPaySheet shows it negated and subtracts it from the amount.</summary>
		public static double GetMerchantFee(CareCreditWebResponse careCreditWebResponse) {
			if(careCreditWebResponse==null) {
				return 0;
			}
			return Math.Abs(CareCreditJson.ReadPullback(careCreditWebResponse.LastResponseStr,isQuickScreen:false).MerchantFee);
		}

		///<summary>The staff user recorded on the original transaction, else the current user's name.</summary>
		public static string GetUserName(CareCreditWebResponse careCreditWebResponse) {
			string userName="";
			if(careCreditWebResponse!=null) {
				userName=CareCreditJson.ReadPullback(careCreditWebResponse.LastResponseStr,isQuickScreen:false).UserName;
			}
			if(userName=="") {
				userName=GetCurrentUserName();
			}
			return userName;
		}

		private static string GetCurrentUserName() {
			try {
				return Security.CurUser?.UserName??"";
			}
			catch(Exception ex) {
				ex.DoNothing();
				return "";
			}
		}

		///<summary>The batch result stored in the row, or null.</summary>
		public static CareCreditQSBatchResponse GetBatchResponse(CareCreditWebResponse careCreditWebResponse) {
			return CareCreditQSBatchResponse.From(careCreditWebResponse);
		}
		#endregion Stored results

		#region Patients and locations
		///<summary>True for a patient with a real birth date (year after 1880) under 18. Matches the minor rule in CareCreditWebResponses.</summary>
		public static bool IsPatAMinor(Patient patient) {
			if(patient==null || (patient.IsBirthdateTold && patient.Birthdate.Year<=1880)) {
				return false;
			}
			return patient.Age<18;
		}

		///<summary>True if staff may not submit credit applications for patients at this clinic (or the practice): California locations, under the
		///state law in force since 2020-07-01. The patient applies directly with CareCredit instead; purchases still work.</summary>
		public static bool IsStaffApplicationRestricted(long clinicNum) {
			Meth.NoCheckMiddleTierRole();
			string state="";
			try {
				if(PrefC.HasClinicsEnabled && clinicNum>0) {
					state=Clinics.GetClinic(clinicNum)?.State??"";
				}
				if(string.IsNullOrWhiteSpace(state)) {
					state=PrefC.GetString(PrefName.PracticeST);
				}
			}
			catch(Exception ex) {
				ex.DoNothing();
			}
			return IsCaliforniaState(state);
		}

		///<summary>True for "CA" or "California", in any letter case.</summary>
		public static bool IsCaliforniaState(string state) {
			string stateTrim=(state??"").Trim();
			return stateTrim.Equals("CA",StringComparison.OrdinalIgnoreCase) || stateTrim.Equals("California",StringComparison.OrdinalIgnoreCase);
		}
		#endregion Patients and locations

		#region Configuration
		///<summary>True while the program link is enabled: the CareCredit buttons show. Whether it is usable (credentials, settings, a passing test)
		///is the OpenPMS API's to say; it refuses a page with its problems (program_link_not_usable). Never calls anyone.</summary>
		public static bool IsEnabled() {
			try {
				return FuncIsEnabled();
			}
			catch(Exception ex) {
				ex.DoNothing();
				return false;
			}
		}

		///<summary>"" if the setup window may use configNew (Test connection, Save); otherwise why not. The settings that decide where the client
		///secret and patient data go (CareCreditConfig.GetDestinationChanges) are high security, like the secret itself: without
		///ManageHighSecurityProgProperties they can't differ from configSaved. Otherwise a user who may not see or edit the secret could point the
		///API host at a server of their own and have Test connection send the saved secret there.</summary>
		public static string GetConnectionChangeProblem(CareCreditConfig configSaved,CareCreditConfig configNew,bool hasHighSecurityPermission) {
			if(hasHighSecurityPermission) {
				return "";
			}
			List<string> listChanges=CareCreditConfig.GetDestinationChanges(configSaved,configNew);
			if(listChanges.Count==0) {
				return "";
			}
			return Lans.g("CareCredit","Changing where CareCredit sends the client secret and patient data needs the 'Manage High Security Program "
				+"Properties' permission. Changed")+":\r\n"+string.Join("\r\n",listChanges);
		}

		#endregion Configuration
	}
}
