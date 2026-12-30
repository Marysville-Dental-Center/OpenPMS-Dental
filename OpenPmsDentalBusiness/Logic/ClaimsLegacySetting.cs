// CLAIMS-MOVE (docs/specs/claims-move-program.md, section 2; the owner, 2026-12-16: "Can we keep these in the program, call it legacy Open Dental?
// Have a setting to switch it on or off."): the program's two settings of the claims area, kept in its own settings table forksetting (CLAUDE.md:
// no rows of the program's own in Open Dental's tables): Legacy Open Dental claims (ClaimsLegacyProgram), which says whether the program or the
// OpenPMS API owns the claims area of this database, and the time the API makes each day's claims (ClaimCreationTime).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	///<summary>LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, sections 8.1 and 9): what the setting's two rows say of the claims area, as the API reads them.</summary>
	public enum ClaimsAreaOwner {
		///<summary>The program owns the area and sends: the setting is on (or was never written), without the second row.</summary>
		Program,
		///<summary>The API owns the area once it serves it, and sends: the setting is off.</summary>
		Api,
		///<summary>The API owns the area and the program sends: the setting is on, and the second row says that every program on this database leaves the area to the API.</summary>
		ApiProgramSends,
	}

	///<summary>What a change of Legacy Open Dental claims did.</summary>
	public enum ClaimsLegacySaveResult {
		///<summary>The setting already had the value: nothing was written.</summary>
		Unchanged,
		///<summary>Saved through the OpenPMS API's setClaimsOwner (the API wrote the row and the security log).</summary>
		SavedByApi,
		///<summary>Saved by the program (ForkSettings.Save): the API's capabilities were read and do not list setClaimsOwner, so nothing of the area is
		///the API's.</summary>
		SavedByProgram,
	}

	///<summary>The claims area's settings (forksetting). Legacy Open Dental claims: 0 off (the OpenPMS API owns the area once it serves it), 1 on (the
	///program owns it with its own claim connections). Fork step 2026121651 writes 0 when the key has no row; a missing row is read as on, by the
	///API and by the program alike, so missing never means off. ClaimCreationTime: HH:mm:ss, missing 19:00:00; read by the API's ClaimCreation job.
	///</summary>
	public static class ClaimsLegacySetting {
		///<summary>The forksetting key of Legacy Open Dental claims.</summary>
		public const string KEY_LEGACY="ClaimsLegacyProgram";
		///<summary>The forksetting key of the second row, 1: Legacy Open Dental claims says only who sends. The release that leaves the area to the API adds it, whatever the setting's value,
		///with its schema step (slice LS-8); it is never edited. Until then no database has it, and nothing of this changes anything.</summary>
		public const string KEY_SENDING_ONLY="ClaimsLegacySendingOnly";
		///<summary>The forksetting key of the time the API makes each day's claims.</summary>
		public const string KEY_CREATION_TIME="ClaimCreationTime";
		///<summary>The fork step that writes the legacy setting's row, off.</summary>
		public const string STEP_LEVEL="2026121651";
		///<summary>The format the API reads ClaimCreationTime in.</summary>
		public const string FORMAT_TIME="hh\\:mm\\:ss";//TimeSpan's hours are hh (its HH throws)
		///<summary>The prefix of the security log entry of a change the program saves itself.</summary>
		public const string LOG_PREFIX="Clearinghouses, claims: ";
		///<summary>The setting's name, in the owner's words (2026-12-16: "call it legacy Open Dental"): Open Dental's claims code kept in the program.
		///</summary>
		public const string TextLegacyName="Legacy Open Dental claims";
		///<summary>The line beside it in Clearinghouses.</summary>
		public const string TextLegacyHelp="On: Open PMS makes and sends claims itself, through the clearinghouses above. Off: the OpenPMS API "
			+"does, once it serves claims.";
		///<summary>LEGACY-SEND, slice LS-6: the same line once the second row is there: the setting says only who sends.</summary>
		public const string TextLegacyHelpSendingOnly="On: Open PMS sends claims and gets reports through the clearinghouses above. Off: the OpenPMS API does. Claims are made and kept by the OpenPMS API "
			+"either way.";
		///<summary>Before the setting is switched off while reports of the program's own sends may still come (section 9).</summary>
		public const string TextReportsFirst="Open PMS sent claims through the clearinghouses above in the last 14 days. Once the OpenPMS API sends the claims, the reports about them no longer arrive by "
			+"themselves.\r\n\r\nClick Get Reports in Insurance Claims first. Change the setting now anyway?";
		///<summary>How long reports of a claim are expected.</summary>
		public const int DAYS_REPORTS=14;
		///<summary>What a send, a reversal or a request over Canada's network says while the program sends and the API keeps the claims.</summary>
		public const string TextCanadaNotSent="This version of Open PMS does not send to Canada's claim network while the OpenPMS API keeps the claims. Nothing was sent.";
		public const string TextCanadaNotStarted="This version of Open PMS does not start on a computer set to Canada while Legacy Open Dental claims is on: the OpenPMS API keeps the "
			+"claims now, and it does not know Canada's rules for them yet. The database is updated already, so the version you had does not open it any more: to go on with that version, the backup made before the "
			+"update has to be put back. Ask your administrator.";
		public const string TextLegacyNotChanged="The claims setting was not changed.";
		public const string TextLegacyChanged="The claims setting was changed. Restart Open PMS on every computer.";
		///<summary>ClaimCreationTime when it has no row (the specification's default).</summary>
		public static readonly TimeSpan CreationTimeDefault=new TimeSpan(19,0,0);

		#region Legacy Open Dental claims
		///<summary>Whether Legacy Open Dental claims is on (from the cache): a missing or blank row is on, as the API reads it.</summary>
		public static bool IsLegacyOn() {
			return IsLegacyOnFromValue(ForkSettings.GetCachedOrDefault(KEY_LEGACY,null));
		}

		///<summary>The stored value read as the API reads it: on (the program owns the area) unless the trimmed value is 0, so a missing, blank or
		///stray value neither component wrote never hands the area to the API.</summary>
		public static bool IsLegacyOnFromValue(string? value) {
			return value?.Trim()!="0";
		}

		public static string GetTextLegacyHelp(bool isSendingOnlyRow) {
			return isSendingOnlyRow ? TextLegacyHelpSendingOnly : TextLegacyHelp;
		}

		///<summary>LEGACY-SEND, slice LS-6: whether staff read TextReportsFirst before the change: only when the program stops sending for the API, and it sent something lately through a connection of its
		///own. funcHasSendsSince asks the API; when it does not answer, the change itself says so.</summary>
		public static bool IsReportsFirst(bool isOnNew,ClaimsAreaOwner? claimsAreaOwner,DateTimeOffset dateTimeNow,Func<DateTimeOffset,bool> funcHasSendsSince) {
			if(isOnNew || claimsAreaOwner!=ClaimsAreaOwner.ApiProgramSends) {
				return false;
			}
			try {
				return funcHasSendsSince(dateTimeNow.AddDays(-DAYS_REPORTS));
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: the sends of the last days were not read: "+ex.ToLogLine());
				return false;
			}
		}

		///<summary>Whether the second row is there with 1 (from the cache).</summary>
		public static bool IsSendingOnlyRow() {
			return IsSendingOnlyFromValue(ForkSettings.GetCachedOrDefault(KEY_SENDING_ONLY,null));
		}

		///<summary>Only 1 counts, trimmed, as the API reads it: any other value leaves the area to the program, as no row does.</summary>
		public static bool IsSendingOnlyFromValue(string? value) {
			return value?.Trim()=="1";
		}

		///<summary>Whose the claims area is by the two rows (from the cache). Throws ApiAreaUnavailableException when they could not be read: a row that is missing says that the area is the
		///program's, a row that could not be read says nothing, and then nothing is sent or written.</summary>
		public static ClaimsAreaOwner GetOwner() {
			return TryGetOwner()??throw ApiAreaUnavailableException.MakeClaimsSettingNotRead();
		}

		///<summary>GetOwner, null when the rows could not be read. Never throws.</summary>
		public static ClaimsAreaOwner? TryGetOwner() {
			if(!ForkSettings.TryGetCached(KEY_LEGACY,out string? valueLegacy) || !ForkSettings.TryGetCached(KEY_SENDING_ONLY,out string? valueSendingOnly)) {
				return null;
			}
			return GetOwnerFromValues(valueLegacy,valueSendingOnly);
		}

		///<summary>GetOwner of the stored values. Without the setting's own row nothing is the API's, whatever the second one says: as the API reads them.</summary>
		public static ClaimsAreaOwner GetOwnerFromValues(string? valueLegacy,string? valueSendingOnly) {
			if(!IsLegacyOnFromValue(valueLegacy)) {
				return ClaimsAreaOwner.Api;
			}
			return valueLegacy!=null && IsSendingOnlyFromValue(valueSendingOnly) ? ClaimsAreaOwner.ApiProgramSends : ClaimsAreaOwner.Program;
		}

		///<summary>Canada comes later, as its own step (slice LS-7; owner, 2026-12-22): why the program does not start, on a computer set to Canada, for a practice whose claims the API
		///keeps and the program sends; "" when it may, also when that could not be read (null): each send is refused then.</summary>
		public static string GetCanadaRefusal(ClaimsAreaOwner? claimsAreaOwner,string cultureName) {
			return claimsAreaOwner==ClaimsAreaOwner.ApiProgramSends && cultureName.EndsWith("CA",StringComparison.Ordinal) ? TextCanadaNotStarted : "";
		}

		///<summary>Changes Legacy Open Dental claims. Through the API's setClaimsOwner when its capabilities list it (getClaimsOwner first, for the
		///ETag); by the program (ForkSettings.Save, Setup) when they are read and do not. Throws ApiAreaUnavailableException when they cannot be read
		///(no API address on this computer, the API not answering): the API may own the area, and only it can tell whether anything is in flight.
		///Throws ApiException 409 claims_in_flight (ClaimsInFlightException, with what is in flight) when the API refuses; the old value stays.
		///After a save by the API, the cache is refreshed and the other computers are signalled.</summary>
		public static ClaimsLegacySaveResult SaveLegacy(bool isOn) {
			if(IsLegacyOn()==isOn && ForkSettings.GetCachedOrDefault(KEY_LEGACY,null)!=null) {
				return ClaimsLegacySaveResult.Unchanged;
			}
			bool isOwnerServed=GetIsOwnerServed();
			ClaimsLegacySaveResult claimsLegacySaveResult=SaveLegacy(isOn,isOwnerServed,ApiClaims.GetOwner,ApiClaims.SetOwner,SaveByProgram);
			if(claimsLegacySaveResult==ClaimsLegacySaveResult.SavedByApi) {
				ForkSettings.GetTableFromCache(true);
				Signalods.SetInvalid(InvalidType.Prefs);
			}
			return claimsLegacySaveResult;
		}

		///<summary>SaveLegacy with its inputs, for the tests: isOwnerServed, whether the API lists getClaimsOwner and setClaimsOwner; funcGetOwner and
		///funcSetOwner call them; actionSaveByProgram writes the row itself.</summary>
		public static ClaimsLegacySaveResult SaveLegacy(bool isOn,bool isOwnerServed,Func<ApiResponse<ClaimsOwner>> funcGetOwner,
			Func<bool,string,ClaimsOwner> funcSetOwner,Action<bool> actionSaveByProgram)
		{
			if(!isOwnerServed) {
				actionSaveByProgram(isOn);
				return ClaimsLegacySaveResult.SavedByProgram;
			}
			ApiResponse<ClaimsOwner> apiResponse=funcGetOwner();
			if(apiResponse.Value!.PreferenceExists && apiResponse.Value.LegacyProgram==isOn) {
				return ClaimsLegacySaveResult.Unchanged;
			}
			try {
				funcSetOwner(isOn,apiResponse.ETag);
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code==ApiClaims.CodeClaimsInFlight) {
				throw new ClaimsInFlightException(ex,ApiClaims.GetInFlightText(apiResponse.Value.InFlight));
			}
			return ClaimsLegacySaveResult.SavedByApi;
		}

		///<summary>Whether this computer's API lists the setting's owner operations. Throws ApiAreaUnavailableException when that cannot be told.</summary>
		private static bool GetIsOwnerServed() {
			if(ApiConnection.GetAddress()==null) {
				throw ApiAreaUnavailableException.MakeNoAddress(ApiArea.Claims);
			}
			if(ApiConnection.FailFast.IsFailing()) {
				throw ApiAreaUnavailableException.MakeNotAnswering(ApiArea.Claims,ApiConnection.GetAddressText());
			}
			SystemCapabilities? systemCapabilities;
			try {
				systemCapabilities=ApiConnection.GetCapabilitiesOpening();
			}
			catch(ApiException ex) when(ex.Status==0 && ex.Code!="signed_out" && !(ex is ApiConfigurationException)) {
				ApiConnection.FailFast.NoteFailure();
				throw ApiAreaUnavailableException.MakeNotAnswering(ApiArea.Claims,ApiConnection.GetAddressText(),ex);
			}
			if(systemCapabilities==null) {
				throw ApiAreaUnavailableException.MakeNotAnswering(ApiArea.Claims,ApiConnection.GetAddressText());
			}
			return ApiClaims.IsOwnerServed(systemCapabilities);
		}

		private static void SaveByProgram(bool isOn) {
			ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey=KEY_LEGACY,SettingValue=isOn ? "1" : "0" } },EnumPermType.Setup,LOG_PREFIX);
		}
		#endregion Legacy Open Dental claims

		#region ClaimCreationTime
		///<summary>The time the API makes each day's claims (from the cache): the stored time, or CreationTimeDefault when it has no row or is not a
		///time.</summary>
		public static TimeSpan GetCreationTime() {
			return ParseCreationTime(ForkSettings.GetCachedOrDefault(KEY_CREATION_TIME,null))??CreationTimeDefault;
		}

		///<summary>A stored value read as a time of day (HH:mm:ss, or HH:mm), or null when it is missing or not one.</summary>
		public static TimeSpan? ParseCreationTime(string? value) {
			if(string.IsNullOrWhiteSpace(value)) {
				return null;
			}
			string text=value!.Trim();
			foreach(string format in new[] { FORMAT_TIME,"h\\:mm\\:ss","hh\\:mm","h\\:mm" }) {
				if(TimeSpan.TryParseExact(text,format,CultureInfo.InvariantCulture,out TimeSpan timeSpan) && timeSpan>=TimeSpan.Zero
					&& timeSpan<TimeSpan.FromDays(1))
				{
					return timeSpan;
				}
			}
			return null;
		}

		///<summary>The value the API reads: HH:mm:ss, seconds dropped to whole seconds.</summary>
		public static string FormatCreationTime(TimeSpan timeSpan) {
			TimeSpan timeSpanWhole=new TimeSpan(timeSpan.Hours,timeSpan.Minutes,timeSpan.Seconds);
			return timeSpanWhole.ToString(FORMAT_TIME,CultureInfo.InvariantCulture);
		}

		///<summary>Saves the time (Setup permission, security log). Returns whether it changed. Throws ArgumentOutOfRangeException for a time outside
		///the day.</summary>
		public static bool SaveCreationTime(TimeSpan timeSpan) {
			if(timeSpan<TimeSpan.Zero || timeSpan>=TimeSpan.FromDays(1)) {
				throw new ArgumentOutOfRangeException(nameof(timeSpan),"A time of day.");
			}
			List<string> listChanged=ForkSettings.Save(new List<ForkSetting> {
				new ForkSetting { SettingKey=KEY_CREATION_TIME,SettingValue=FormatCreationTime(timeSpan) } },EnumPermType.Setup,LOG_PREFIX);
			return listChanged.Count>0;
		}
		#endregion ClaimCreationTime
	}

	///<summary>setClaimsOwner refused with 409 claims_in_flight: anything of the claims area is under way in the API. Message: the API's words, then
	///what is under way.</summary>
	public sealed class ClaimsInFlightException:ApiException {
		public string InFlightText { get; }

		public ClaimsInFlightException(ApiException apiException,string inFlightText)
			:base(apiException.OperationId,apiException.Status,apiException.Code,apiException.RequestId,
				(apiException.Message+(inFlightText=="" ? "" : " "+inFlightText)).Trim(),null,apiException)
		{
			InFlightText=inFlightText;
		}
	}
}
