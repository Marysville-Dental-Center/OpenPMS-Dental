// DentalXChange: the partner identity (Client and Service ID) that DentalXChange's SOAP web services and claim upload expect next to the office's
// clearinghouse login. DentalXChange issues it to the practice-management software it works with. Open Dental's own values used to be compiled in;
// this fork compiles in nothing. The office enters what DentalXChange issued to it, and until it does every call that needs the identity is off.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using CodeBase;

namespace OpenPmsDentalBusiness.VendorDirect.DentalXChange {
	///<summary>The office's DentalXChange partner identity, kept in two of the program's settings (forksetting, KEY_CLIENT and KEY_SERVICE_ID;
	///FORKSET-2 moved them from the preference rows ForkDxcPartnerClient and ForkDxcPartnerServiceID). Rows are written the first time the office
	///saves a value, so an adopted Open Dental database reads as blank. Blank means "not set up": DentalXChange calls that send the identity (claim
	///upload, eligibility, ERA download, payer list, attachments through the partner service, claim validation through the DWS service) refuse to
	///run and make no network call. XConnect calls send the office's own API key instead and do not need it.</summary>
	public class DxcPartnerIdentity {
		public const string KEY_CLIENT="DxcPartnerClient";
		public const string KEY_SERVICE_ID="DxcPartnerServiceID";

		///<summary>The partner name DentalXChange issued (sent as Client, and as UploaderName on claim upload).</summary>
		public string Client="";
		///<summary>The DCI web service ID DentalXChange issued, exactly as issued.</summary>
		public string ServiceID="";

		public DxcPartnerIdentity() {
		}

		public DxcPartnerIdentity(string client,string serviceID) {
			Client=(client??"").Trim();
			ServiceID=(serviceID??"").Trim();
		}

		///<summary>True when both values are set. Nothing that needs the identity runs otherwise.</summary>
		public bool IsConfigured {
			get {
				return !string.IsNullOrWhiteSpace(Client) && !string.IsNullOrWhiteSpace(ServiceID);
			}
		}

		///<summary>The identity from the cache of the program's settings. Missing rows read as blank. Never throws.</summary>
		public static DxcPartnerIdentity GetCur() {
			Meth.NoCheckMiddleTierRole();
			return new DxcPartnerIdentity(ForkSettings.GetCachedOrDefault(KEY_CLIENT,""),ForkSettings.GetCachedOrDefault(KEY_SERVICE_ID,""));
		}

		///<summary>READS-SETUP: whether this computer was told both values. The OpenPMS API leaves them out of the settings.</summary>
		public static bool IsKnown() {
			Meth.NoCheckMiddleTierRole();
			return ForkSettings.IsValueKnown(KEY_CLIENT) && ForkSettings.IsValueKnown(KEY_SERVICE_ID);
		}

		///<summary>READS-SETUP: Save for a window that could not show them: null keeps what is stored, "" takes it away.</summary>
		public static void SaveTyped(string client,string serviceID) {
			Meth.NoCheckMiddleTierRole();
			List<ForkSetting> listSettings=new List<ForkSetting>();
			if(client!=null) {
				listSettings.Add(new ForkSetting { SettingKey=KEY_CLIENT,SettingValue=client.Trim() });
			}
			if(serviceID!=null) {
				listSettings.Add(new ForkSetting { SettingKey=KEY_SERVICE_ID,SettingValue=serviceID.Trim() });
			}
			if(listSettings.Count>0) {
				ForkSettings.Save(listSettings,EnumPermType.Setup,"");
			}
		}

		///<summary>The identity that came with the row's sign-in, else the one of the program's settings. clearinghouse may be null.</summary>
		public static DxcPartnerIdentity GetFor(Clearinghouse clearinghouse) {
			return clearinghouse?.PartnerOfSignIn??GetCur();
		}

		///<summary>The identity (GetFor), or an ODException with GetNotConfiguredMessage() when it is not set up. Call before any DentalXChange call that sends
		///it, so an office without its own identity never sends a blank or borrowed one.</summary>
		public static DxcPartnerIdentity GetConfiguredOrThrow(Clearinghouse clearinghouse=null) {
			Meth.NoCheckMiddleTierRole();
			DxcPartnerIdentity identity=GetFor(clearinghouse);
			if(!identity.IsConfigured) {
				throw new ODException(GetNotConfiguredMessage());
			}
			return identity;
		}

		public static string GetNotConfiguredMessage() {
			return Lans.g("ClaimConnect","DentalXChange is not set up: enter the partner Client and Service ID that DentalXChange issued to this office in "
				+"Setup > Family / Insurance > Clearinghouses, on the ClaimConnect clearinghouse.");
		}

		///<summary>Stores both values (trimmed) through ForkSettings.Save (Setup, the permission of the Clearinghouses window; one security-log entry
		///that names no value; the preference signal). Returns true if anything changed.</summary>
		public static bool Save(string client,string serviceID) {
			Meth.NoCheckMiddleTierRole();
			DxcPartnerIdentity identityOld=GetCur();
			DxcPartnerIdentity identityNew=new DxcPartnerIdentity(client,serviceID);
			if(identityOld.Client==identityNew.Client && identityOld.ServiceID==identityNew.ServiceID) {
				return false;
			}
			List<ForkSetting> listSettings=new List<ForkSetting> {
				new ForkSetting { SettingKey=KEY_CLIENT,SettingValue=identityNew.Client },
				new ForkSetting { SettingKey=KEY_SERVICE_ID,SettingValue=identityNew.ServiceID },
			};
			return ForkSettings.Save(listSettings,EnumPermType.Setup,"").Count>0;
		}
	}
}
