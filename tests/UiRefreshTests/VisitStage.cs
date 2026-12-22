// SCRIBE-8b: recorded visits for the pictures that have a database but no OpenPMS API: a sign-in at a practice that records visits (or, for the picture
// before, does not), with no microphone, no bar and no window of a recording. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace UiRefreshTests {
	internal sealed class VisitStage:IVisitDesk,IVisitBars {
		private readonly string _folder=Path.Combine(Path.GetTempPath(),"OpmsVisitStage"+Guid.NewGuid().ToString("N"));
		private readonly PerioVoiceStage _perioVoiceStage=new PerioVoiceStage();
		public DictationHost Host { get; }
		public DocumentWindows Windows { get; }
		#pragma warning disable CS0067//no visit is recorded here
		public event Action<VisitBarButton>? Pressed;
		public event Action? Opened;
		#pragma warning restore CS0067

		public VisitStage(System.Windows.Forms.Form formMain,bool isOn,long appointmentTypeNum=0) {
			SpeechSetup speechSetup=SpeechSetup.ForTests(DictationFolder.ForTests(@"\\files.example.com\dictation"),hasTranscriber:false,hasDevices:false,areDraftsOn:true,hasAftercare:true,
				visitSettings:isOn ? VisitSettings.ForTests("The practice's text.",1,"The announcement.",new[] { appointmentTypeNum }) : VisitSettings.Off);
			Func<ApiSession> funcSession=() => throw new InvalidOperationException("There is no API here.");
			Host=new DictationHost(new DictationHostParts(() => funcSession,new DictationRecords(),_perioVoiceStage,_perioVoiceStage,
				() => throw new InvalidOperationException("Nothing is recorded here."),(x,y) => speechSetup,
				() => new DictationOutbox(Path.Combine(_folder,"outbox"),"api.example.com",1,TimeProvider.System,x => { }))
			{
				FuncUser=() => (1,0),ActionBackground=x => x(),ActionLog=x => { },
			},_perioVoiceStage);
			Host.AddVisits(this,new VisitParts(() => new VisitOutbox(Path.Combine(_folder,"visits"),"api.example.com",1,TimeProvider.System,x => { }),
				() => throw new InvalidOperationException("Nothing is recorded here."),x => throw new InvalidOperationException("There is no API here."),x => null));
			Windows=new DocumentWindows(Host,formMain);
			Host.Start();
		}

		public IVisitBars Bars {
			get {
				return this;
			}
		}

		public IVisitWindow OpenVisit(VisitWindowOptions visitWindowOptions) {
			throw new InvalidOperationException("Nothing is recorded here.");
		}

		public IVisitReviewWindow OpenReview(VisitReviewWindowOptions visitReviewWindowOptions) {
			throw new InvalidOperationException("Nothing is reviewed here.");
		}

		public void SetTicking(bool isOn) {
		}

		public void Show(VisitIndicator visitIndicator,IReadOnlyList<VisitBarButton> listButtons) {
		}

		public string Look() {
			return "";
		}

		public void Dispose() {
			Host.Dispose();
			_perioVoiceStage.Dispose();
			if(Directory.Exists(_folder)) {
				Directory.Delete(_folder,recursive:true);
			}
		}
	}
}
