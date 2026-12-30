// SCRIBE-1 (docs/specs/scribe-1-dictation.md, sections 1, 5 and 9): whether dictation is there for the signed-in user and why not, with no window.
// SpeechSetup is what one sign-in read: the capabilities (the six job operations; the transcription computer's state, the providers' devices and
// Feature SpeakingProvider when listed) and the practice's settings, Speech.Enabled and Speech.DictationFolder (and Speech.DraftsEnabled, SCRIBE-3, for an API
// that serves createSpeechDraft). Once read it is kept when the API
// does not answer later (U8): Dictate is greyed then and says why, never taken away.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Speech {
	public enum SpeechState {
		///<summary>No OpenPMS API address on this computer.</summary>
		Off,
		///<summary>The user has no Dictate permission.</summary>
		NoPermission,
		///<summary>The API could not be asked yet; asked again at every refresh.</summary>
		Unavailable,
		///<summary>The API does not serve dictation (an older API, or its speech part turned off); asked again at every refresh.</summary>
		NotServed,
		///<summary>The practice has not turned dictation on, or has not named the dictation folder.</summary>
		TurnedOff,
		///<summary>Turned on, but the folder saved is not a shared folder: nothing can be recorded until Setup > Chart > Dictation is corrected.</summary>
		BadFolder,
		Available,
	}

	///<summary>Dictation for one sign-in, as last read. Immutable; Read makes a new one.</summary>
	public sealed class SpeechSetup {
		public const string KeyEnabled="Speech.Enabled";
		public const string KeyDictationFolder="Speech.DictationFolder";
		public const string KeyRetentionDays="Speech.RetentionDays";
		public const string KeyDraftsEnabled="Speech.DraftsEnabled";
		///<summary>The specification's default: how long an unreviewed job, and here a recording never sent, is kept.</summary>
		public const int DefaultRetentionDays=7;
		public SpeechState State { get; private set; }
		///<summary>Where recordings go; null unless Available.</summary>
		public DictationFolder? Folder { get; private set; }
		public int RetentionDays { get; private set; }=DefaultRetentionDays;
		public bool HasTranscriber { get; private set; }
		///<summary>The API answers the practice's own terms for the prompt.</summary>
		public bool HasPracticeTerms { get; private set; }
		public bool HasDevices { get; private set; }
		public bool HasSpeakingProvider { get; private set; }
		///<summary>SCRIBE-5b: live phrases are served, so the Perio Chart can be charted by voice through the transcription computer.</summary>
		public bool HasPhrases { get; private set; }
		///<summary>The practice turned drafts by the language model on, and the API makes them.</summary>
		public bool AreDraftsOn { get; private set; }
		///<summary>SCRIBE-7: a visit summary may have general aftercare in it.</summary>
		public bool HasAftercare { get; private set; }
		///<summary>A template's draft answers by place, and a Note is filled into a template too.</summary>
		public bool HasTemplateAnswers { get; private set; }
		///<summary>Write Again sends what to change beside the text a document is written from.</summary>
		public bool HasDocumentChange { get; private set; }
		///<summary>What is taken out before sending is named by its kind.</summary>
		public bool HasPlaceholderKinds { get; private set; }
		///<summary>SCRIBE-8: whether visits are recorded at this practice and at which appointment types, as last read: for showing Record Visit. What is needed to
		///record one is read again at each start (VisitSettings.Read).</summary>
		public VisitSettings Visits { get; private set; }=VisitSettings.Off;
		///<summary>False when the last read got no answer and an earlier one's values are kept.</summary>
		public bool IsAnswering { get; private set; }=true;
		///<summary>Why the last read failed, or why the folder cannot be used, in staff words; "" otherwise.</summary>
		public string Reason { get; private set; }="";

		private SpeechSetup(SpeechState speechState) {
			State=speechState;
		}

		///<summary>Whether a refresh asks again: everything but no address and no permission, since settings change while staff work.</summary>
		public bool IsRecheckDue {
			get {
				return State!=SpeechState.Off && State!=SpeechState.NoPermission;
			}
		}

		///<summary>Reads the capabilities and the settings through the user's session, only with an address and the permission. speechSetupKnown: this
		///sign-in's last one, kept (not answering) when the API does not answer. Never throws an ApiException. Call it on a background thread.</summary>
		public static SpeechSetup Read(bool hasAddress,Func<EnumPermType,bool> funcIsAuthorized,Func<ApiSession> funcSession,ApiETags apiETags,
			SpeechSetup? speechSetupKnown=null,Action<string>? actionLog=null)
		{
			if(!hasAddress) {
				return new SpeechSetup(SpeechState.Off);
			}
			if(!funcIsAuthorized(EnumPermType.SpeechDictate)) {
				return new SpeechSetup(SpeechState.NoPermission);
			}
			try {
				SystemCapabilities systemCapabilities=funcSession().Send<SystemCapabilities>(
					new ApiCall(ApiOperations.GetCapabilities) { IsBackground=speechSetupKnown!=null }).Value!;
				if(!SpeechEntry.IsServed(systemCapabilities)) {
					return new SpeechSetup(SpeechState.NotServed);
				}
				JsonObject jsonObjectValues=new ApiSettingsClient(funcSession,apiETags).GetValues(ApiSettingsParts.Speech).Values;
				return FromValues(systemCapabilities,jsonObjectValues);
			}
			catch(ApiException ex) {
				(actionLog??ApiLog.Write)("Dictation: the setup could not be read: "+ex.ToLogLine());
				bool isKept=speechSetupKnown!=null && (speechSetupKnown.State==SpeechState.Available || speechSetupKnown.State==SpeechState.BadFolder);
				SpeechSetup speechSetup=isKept ? (SpeechSetup)speechSetupKnown!.MemberwiseClone() : new SpeechSetup(SpeechState.Unavailable);
				speechSetup.IsAnswering=false;
				speechSetup.Reason=ex.Message;
				return speechSetup;
			}
		}

		///<summary>The setup of these capabilities and the Speech part's values. A value missing, or of another type, reads as its default.</summary>
		public static SpeechSetup FromValues(SystemCapabilities systemCapabilities,JsonObject jsonObjectValues) {
			SpeechSetup speechSetup=new SpeechSetup(SpeechState.TurnedOff);
			speechSetup.HasTranscriber=ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.GetSpeechTranscriber.OperationId })
				&& ApiRouting.IsFeatureServed(systemCapabilities,SpeechClient.ResourceTranscriber,SpeechClient.FeatureTranscriberState);
			speechSetup.HasPracticeTerms=ApiRouting.IsFeatureServed(systemCapabilities,SpeechClient.ResourceTranscriber,SpeechClient.FeaturePracticeTerms);
			speechSetup.HasDevices=ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.ListSpeechDevices.OperationId });
			speechSetup.HasSpeakingProvider=ApiRouting.IsFeatureServed(systemCapabilities,SpeechClient.ResourceJobs,SpeechClient.FeatureSpeakingProvider);
			speechSetup.HasPhrases=ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.TranscribeSpeechPhrase.OperationId });
			if(jsonObjectValues[KeyRetentionDays] is JsonValue jsonValueDays && jsonValueDays.TryGetValue(out int days) && days>=1 && days<=90) {
				speechSetup.RetentionDays=days;
			}
			speechSetup.AreDraftsOn=ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.CreateSpeechDraft.OperationId })
				&& jsonObjectValues[KeyDraftsEnabled] is JsonValue jsonValueDrafts && jsonValueDrafts.TryGetValue(out bool areDraftsOn) && areDraftsOn;
			speechSetup.HasAftercare=ApiRouting.IsFeatureServed(systemCapabilities,SpeechClient.ResourceJobs,SpeechClient.FeatureAftercare);
			speechSetup.HasTemplateAnswers=ApiRouting.IsFeatureServed(systemCapabilities,SpeechClient.ResourceJobs,SpeechClient.FeatureTemplateAnswers);
			speechSetup.HasDocumentChange=ApiRouting.IsFeatureServed(systemCapabilities,SpeechClient.ResourceJobs,SpeechClient.FeatureDocumentChange);
			speechSetup.HasPlaceholderKinds=ApiRouting.IsFeatureServed(systemCapabilities,SpeechClient.ResourceJobs,SpeechClient.FeaturePlaceholderKinds);
			speechSetup.Visits=VisitSettings.FromValues(systemCapabilities,jsonObjectValues);
			bool isEnabled=jsonObjectValues[KeyEnabled] is JsonValue jsonValueEnabled && jsonValueEnabled.TryGetValue(out bool enabled) && enabled;
			string folder=jsonObjectValues[KeyDictationFolder] is JsonValue jsonValueFolder && jsonValueFolder.TryGetValue(out string? text) ? text??"" : "";
			if(!isEnabled || folder.Trim()=="") {
				return speechSetup;
			}
			speechSetup.Folder=DictationFolder.TryParse(folder,out string problem);
			speechSetup.State=speechSetup.Folder==null ? SpeechState.BadFolder : SpeechState.Available;
			speechSetup.Reason=problem;
			return speechSetup;
		}

		///<summary>For the windows' galleries and tests: dictation available with this folder.</summary>
		public static SpeechSetup ForTests(DictationFolder dictationFolder,bool hasTranscriber=true,bool hasDevices=true,bool hasSpeakingProvider=true,
			bool isAnswering=true,bool hasPhrases=true,bool areDraftsOn=false,bool hasAftercare=false,VisitSettings? visitSettings=null,
			bool hasTemplateAnswers=false,bool hasDocumentChange=false,bool hasPlaceholderKinds=false)
		{
			return new SpeechSetup(SpeechState.Available) { Folder=dictationFolder,HasTranscriber=hasTranscriber,HasDevices=hasDevices,
				HasSpeakingProvider=hasSpeakingProvider,HasPhrases=hasPhrases,AreDraftsOn=areDraftsOn,HasAftercare=hasAftercare,
				HasTemplateAnswers=hasTemplateAnswers,HasDocumentChange=hasDocumentChange,HasPlaceholderKinds=hasPlaceholderKinds,
				Visits=visitSettings??VisitSettings.Off,IsAnswering=isAnswering,Reason=isAnswering ? "" : "The OpenPMS API is not answering." };
		}
	}

	///<summary>Where dictation is reached, and what its places say when it cannot be used.</summary>
	public static class SpeechEntry {
		public const string TextNoAddress="This computer is not set up for the OpenPMS API, so there is no dictation. An administrator sets the OpenPMS API's "
			+"address on this computer.";
		public const string TextNoPermission="Your user has no Dictate permission. An administrator can give it in Setup > Users and Security > Security.";
		public const string TextNotServed="The OpenPMS API on this server does not offer dictation.";
		public const string TextTurnedOff="Dictation is turned off. An administrator turns it on, and names the dictation folder, in Setup > Chart > Dictation.";
		public const string TextNotAnswering="The OpenPMS API is not answering, so a dictation cannot be sent now.";

		///<summary>Whether the server serves the six job operations and the settings catalog, which hold everything dictation needs.</summary>
		public static bool IsServed(SystemCapabilities systemCapabilities) {
			return ApiSettingsClient.IsCatalogServed(systemCapabilities) && ApiRouting.IsServed(systemCapabilities,SpeechClient.OperationIdsJobs);
		}

		///<summary>Dictate beside a note, the right-click item and the toolbar's Dictations: dictation is on for the practice and the user may dictate, as
		///read at sign-in (scribing.md, 8.1). Kept while the API does not answer; null (not read yet) shows nothing.</summary>
		public static bool IsShown(SpeechSetup? speechSetup) {
			return speechSetup!=null && (speechSetup.State==SpeechState.Available || speechSetup.State==SpeechState.BadFolder);
		}

		///<summary>Whether Dictate works now; when shown but not usable it is greyed with GetUnavailableText as its tooltip.</summary>
		public static bool IsUsable(SpeechSetup? speechSetup) {
			return GetUnavailableText(speechSetup)=="";
		}

		///<summary>Why dictation cannot be used now, "" when it can.</summary>
		public static string GetUnavailableText(SpeechSetup? speechSetup) {
			if(speechSetup==null) {
				return TextNotAnswering;
			}
			switch(speechSetup.State) {
				case SpeechState.Off:
					return TextNoAddress;
				case SpeechState.NoPermission:
					return TextNoPermission;
				case SpeechState.NotServed:
					return TextNotServed;
				case SpeechState.TurnedOff:
					return TextTurnedOff;
				case SpeechState.BadFolder:
					return "Nothing can be recorded until Setup > Chart > Dictation is corrected: "+speechSetup.Reason;
				case SpeechState.Unavailable:
					return TextNotAnswering;
			}
			return speechSetup.IsAnswering ? "" : TextNotAnswering;
		}
	}
}
