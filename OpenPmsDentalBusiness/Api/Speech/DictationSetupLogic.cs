// SCRIBE-1d (docs/specs/scribe-1-dictation.md, section 8): Setup > Chart > Dictation without its window. DictationSetupClient reads each part of the window on
// its own, so a part the API does not serve or refuses says why and leaves the others usable. Texts of devices and of the API are cleaned and bounded.
// Synchronous: the window calls it on a background thread. What the window says is DictationSetupTexts', its microphone test DictationMicrophoneTest's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>The practice's devices as read, or why they are not shown (Message).</summary>
	public sealed class DictationDevicesRead {
		public string Message { get; set; }="";
		public List<SpeechDevice> Devices { get; set; }=new List<SpeechDevice>();
		public string ETag { get; set; }="";
	}

	///<summary>Who may review for which provider as read, or why it is not shown (Message).</summary>
	public sealed class DictationAssistantsRead {
		public string Message { get; set; }="";
		public List<SpeechReviewAssistant> Assistants { get; set; }=new List<SpeechReviewAssistant>();
		public string ETag { get; set; }="";
	}

	///<summary>The transcription computer as read, or why it is not shown (Message). Queue is null when the API does not say what waits.</summary>
	public sealed class DictationComputerRead {
		public string Message { get; set; }="";
		public SpeechTranscriber? Transcriber { get; set; }
		public SpeechQueue? Queue { get; set; }
		public ApiPracticeTime PracticeTime { get; set; }=new ApiPracticeTime(TimeZoneInfo.Local,true);
	}

	///<summary>What the parts of Setup > Chart > Dictation read and save, for one signed-in session. Reads never throw an ApiException: they say it in Message.
	///Saves throw it.</summary>
	public sealed class DictationSetupClient {
		public const string MessageAssistantsChanged="Who may review was changed on another computer. The list is read again to show the change; then make "
			+"yours again.";
		private readonly Func<ApiSession> _funcSession;
		private readonly string _address;
		private readonly SpeechClient _speechClient;
		private readonly ApiSettingsClient _apiSettingsClient;
		private volatile SystemCapabilities? _systemCapabilities;

		///<summary>address: the API's, for the messages.</summary>
		public DictationSetupClient(Func<ApiSession> funcSession,ApiETags apiETags,string address) {
			_funcSession=funcSession;
			_address=address;
			_speechClient=new SpeechClient(funcSession);
			_apiSettingsClient=new ApiSettingsClient(funcSession,apiETags);
		}

		///<summary>What the API serves, asked once and again after Forget (Reload, and a read that failed).</summary>
		private SystemCapabilities GetCapabilities(bool isBackground) {
			SystemCapabilities? systemCapabilities=_systemCapabilities;
			if(systemCapabilities==null) {
				systemCapabilities=_funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities) { IsBackground=isBackground }).Value!;
				_systemCapabilities=systemCapabilities;
			}
			return systemCapabilities;
		}

		///<summary>The next read asks again what the API serves.</summary>
		public void Forget() {
			_systemCapabilities=null;
		}

		private string GetNotServed(string what) {
			return "The OpenPMS API at "+_address+" "+what;
		}

		public DictationDevicesRead ReadDevices() {
			try {
				if(!ApiRouting.IsServed(GetCapabilities(false),new[] { ApiOperations.ListSpeechDevices.OperationId,ApiOperations.SetSpeechDevices.OperationId })) {
					return new DictationDevicesRead { Message=GetNotServed("does not keep the providers' microphones and buttons. Dictation works without them: "
						+"it starts on the screen, with this computer's microphone.") };
				}
				List<SpeechDevice> listDevices=_speechClient.ListDevices(out string eTag);
				return new DictationDevicesRead { Devices=listDevices,ETag=eTag };
			}
			catch(ApiException ex) {
				Forget();
				return new DictationDevicesRead { Message=ex.Message };
			}
		}

		///<summary>Replaces the whole list. Throws ApiException (DictationSetupTexts.GetDevicesSaveProblem says it), ArgumentException for a list that is
		///not whole.</summary>
		public DictationDevicesRead SaveDevices(List<SpeechDevice> listDevices,string eTag) {
			List<SpeechDevice> listSaved=_speechClient.SetDevices(listDevices,eTag,out string eTagNew);
			return new DictationDevicesRead { Devices=listSaved,ETag=eTagNew };
		}

		public DictationAssistantsRead ReadAssistants() {
			try {
				if(!ApiRouting.IsServed(GetCapabilities(false),new[] { ApiOperations.ListSpeechReviewAssistants.OperationId,
					ApiOperations.SetSpeechReviewAssistants.OperationId }))
				{
					return new DictationAssistantsRead { Message=GetNotServed("does not keep who may review for whom. Each user then reviews only their own "
						+"dictations.") };
				}
				List<SpeechReviewAssistant> listAssistants=_apiSettingsClient.ListReviewAssistants(out string eTag);
				return new DictationAssistantsRead { Assistants=listAssistants.Where(x => x!=null).ToList(),ETag=eTag };
			}
			catch(ApiException ex) {
				Forget();
				return new DictationAssistantsRead { Message=ex.Message };
			}
		}

		///<summary>Replaces the whole list. Throws ApiException; a 412 says MessageAssistantsChanged.</summary>
		public DictationAssistantsRead SaveAssistants(List<SpeechReviewAssistant> listAssistants,string eTag) {
			try {
				List<SpeechReviewAssistant> listSaved=_apiSettingsClient.SetReviewAssistants(listAssistants,eTag,out string eTagNew);
				return new DictationAssistantsRead { Assistants=listSaved,ETag=eTagNew };
			}
			catch(ApiPreconditionFailedException ex) {
				throw ApiPreconditionFailedException.WithMessage(ex.OperationId,ex.Code,ex.RequestId,MessageAssistantsChanged);
			}
		}

		///<summary>isBackground: the tab reads it again on its own, which must not keep the user's session alive.</summary>
		public DictationComputerRead ReadComputer(bool isBackground) {
			try {
				SystemCapabilities systemCapabilities=GetCapabilities(isBackground);
				if(!ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.GetSpeechTranscriber.OperationId })) {
					return new DictationComputerRead { Message=GetNotServed("does not say how the transcription computer is. Recordings are transcribed all the "
						+"same when it runs.") };
				}
				DictationComputerRead dictationComputerRead=new DictationComputerRead { PracticeTime=ApiPracticeTime.FromName(systemCapabilities.TimeZone) };
				dictationComputerRead.Transcriber=_speechClient.GetTranscriber(isBackground);
				if(ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.GetSpeechQueue.OperationId })) {
					try {
						dictationComputerRead.Queue=_speechClient.GetQueue(isBackground);
					}
					catch(ApiException ex) {
						ApiLog.Write("Dictation: the jobs waiting could not be read: "+ex.ToLogLine());//the computer's state is still worth showing
					}
				}
				return dictationComputerRead;
			}
			catch(ApiException ex) {
				Forget();
				return new DictationComputerRead { Message=ex.Message };
			}
		}
	}
}
