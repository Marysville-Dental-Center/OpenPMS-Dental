// READS-FORMS (docs/port-notes/READS-FORMS.md, section 7): the kiosks through the OpenPMS API: the window that a patient fills forms in, and the manager's list. The API keeps which kiosks there are and who is on
// each; the program keeps none of it in terminalactive then.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>What the manager shows: every kiosk, and the forms that wait for the patient who is selected in the program.</summary>
	public sealed class KioskManagerData {
		public IReadOnlyList<FrontdeskKiosk> Kiosks_ { get; }
		public long PatNum { get; }
		///<summary>Last name first; "" for no patient.</summary>
		public string PatName { get; }
		public IReadOnlyList<string> Forms { get; }
		///<summary>A password is needed to close a kiosk.</summary>
		public bool HasClosePassword { get; }

		public KioskManagerData(IReadOnlyList<FrontdeskKiosk> listKiosks,long patNum,string patName,IReadOnlyList<string> listForms,bool hasClosePassword) {
			Kiosks_=listKiosks;
			PatNum=patNum;
			PatName=patName;
			Forms=listForms;
			HasClosePassword=hasClosePassword;
		}
	}

	///<summary>Each call waits for its answer and throws ApiException when there is none, or when it is refused.</summary>
	public static class Kiosks {
		public const string EventUpdated="frontdesk.kiosk.updated";
		private const string NAME_IN_USE="name_in_use";
		private const string KIOSK_NUM="KioskNum";

		///<summary>Whether this build has the kiosks through the API, answered without the API. Reading and writing go together: what one computer writes the other reads.</summary>
		public static bool IsOn => ImageFiles.IsOn;

		///<summary>This program is a kiosk now, without a patient. Null when another kiosk of this computer has the name. What a program left behind that ended without closing its kiosk goes away.</summary>
		public static FrontdeskKiosk? Open(string computerName,string kioskName,int processId,int windowsSession) {
			JsonObject body=new JsonObject { ["ComputerName"]=computerName,["KioskName"]=kioskName,["ProcessId"]=processId,["WindowsSession"]=windowsSession };
			try {
				return ImagesCalls.Save<FrontdeskKiosk>(new object(),ApiOperations.OpenFrontdeskKiosk,body).Value;
			}
			catch(ApiException ex) when(ex.Code==NAME_IN_USE) {
				return null;
			}
		}

		///<summary>Null: it was removed, and the window closes.</summary>
		public static FrontdeskKiosk? Get(long kioskNum) {
			try {
				return SetupListCalls.Send<FrontdeskKiosk>(new ApiCall(ApiOperations.GetFrontdeskKiosk) { PathValues=ToPath(kioskNum) }).Value;
			}
			catch(ApiException ex) when(IsGone(ex)) {
				return null;
			}
		}

		///<summary>patNum: whose waiting forms are asked for too; 0 for none. patNameKnown: their name when it was read before, since only the first asks for it.</summary>
		public static KioskManagerData GetForManager(long patNum,string patNameKnown="") {
			FrontdeskKioskList frontdeskKioskList=SetupListCalls.Send<FrontdeskKioskList>(new ApiCall(ApiOperations.ListFrontdeskKiosks)).Value!;
			if(patNum==0) {
				return new KioskManagerData(frontdeskKioskList.Items,0,"",Array.Empty<string>(),frontdeskKioskList.HasClosePassword);
			}
			string patName=patNameKnown;
			if(patName=="") {
				patName=Rows.ApiRows.GetMany<Patient>(new[] { patNum }).FirstOrDefault()?.GetNameLF()??"";
			}
			return new KioskManagerData(frontdeskKioskList.Items,patNum,patName,GetForms(patNum).Select(x => x.Description).ToList(),frontdeskKioskList.HasClosePassword);
		}

		///<summary>The sheets that wait for the patient, in the order in which a kiosk shows them. Only what a list of them needs.</summary>
		public static List<PatientKioskFormsFormsItem> GetForms(long patNum) {
			return SetupListCalls.Send<PatientKioskForms>(new ApiCall(ApiOperations.GetPatientKioskForms) { PathValues=SetupListCalls.Path("PatNum",patNum) }).Value!.Forms;
		}

		///<summary>Refused (no_forms, occupied), nothing changes.</summary>
		public static FrontdeskKiosk Load(long kioskNum,long patNum) {
			return ImagesCalls.Save<FrontdeskKiosk>(new object(),ApiOperations.LoadFrontdeskKiosk,new JsonObject { ["PatNum"]=patNum },ToPath(kioskNum)).Value!;
		}

		///<summary>Takes the patient off, but only while it is they who are on it. isDone: the patient is through, so their forms don't wait any more either. Null when the kiosk was removed meanwhile.</summary>
		public static FrontdeskKiosk? Clear(long kioskNum,long patNum,bool isDone=false) {
			try {
				return ImagesCalls.Save<FrontdeskKiosk>(new object(),ApiOperations.ClearFrontdeskKiosk,new JsonObject { ["PatNum"]=patNum,["IsDone"]=isDone },ToPath(kioskNum)).Value;
			}
			catch(ApiException ex) when(IsGone(ex)) {
				return null;
			}
		}

		///<summary>The forms that wait for its patient are taken off the queue too. One that is gone is no error.</summary>
		public static void Close(long kioskNum) {
			try {
				SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.CloseFrontdeskKiosk) { PathValues=ToPath(kioskNum) });
			}
			catch(ApiException ex) when(IsGone(ex)) {
				return;
			}
		}

		///<summary>Whether this closes a kiosk; any does where the practice has no password, "" too. The password itself is in no answer.</summary>
		public static bool IsRightPassword(string password) {
			return SetupListCalls.Send<CheckFrontdeskKioskPasswordResponse>(new ApiCall(ApiOperations.CheckFrontdeskKioskPassword) { Body=new CheckFrontdeskKioskPasswordRequest { Password=password } }).Value!.IsRight;
		}

		private static bool IsGone(ApiException apiException) => apiException.Status==404 && apiException.Code=="not_found";

		private static Dictionary<string,long> ToPath(long kioskNum) => SetupListCalls.Path(KIOSK_NUM,kioskNum);
	}
}
