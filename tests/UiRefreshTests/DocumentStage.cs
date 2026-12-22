// SCRIBE-7: documents drafted from the chart for the tests and pictures that have a database but no OpenPMS API: DocumentWindows of a sign-in with drafts
// turned on, and a draft put on the screen as if it had come back. Shared by FB2Tests. No API, no microphone, no language model.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace UiRefreshTests {
	internal sealed class DocumentStage:IDisposable {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private readonly string _folderOutbox=Path.Combine(Path.GetTempPath(),"OpmsDocumentStage"+Guid.NewGuid().ToString("N"));
		private readonly PerioVoiceStage _perioVoiceStage=new PerioVoiceStage();
		private readonly DictationHost _dictationHost;
		public DocumentWindows Windows { get; }

		///<summary>hasAftercare false: an OpenPMS API of before Feature Aftercare.</summary>
		public DocumentStage(Form formMain,bool areDraftsOn=true,bool hasAftercare=true) {
			SpeechSetup speechSetup=SpeechSetup.ForTests(DictationFolder.ForTests(@"\\files.example.com\dictation"),hasTranscriber:false,hasDevices:false,
				areDraftsOn:areDraftsOn,hasAftercare:hasAftercare);
			Func<ApiSession> funcSession=() => throw new InvalidOperationException("There is no API here.");
			_dictationHost=new DictationHost(new DictationHostParts(() => funcSession,new DictationRecords(),_perioVoiceStage,_perioVoiceStage,
				() => throw new InvalidOperationException("Nothing is recorded here."),(x,y) => speechSetup,
				() => new DictationOutbox(_folderOutbox,"api.example.com",1,TimeProvider.System,x => { }))
			{
				FuncUser=() => (1,0),ActionBackground=x => x(),ActionLog=x => { },
			},_perioVoiceStage);
			Windows=new DocumentWindows(_dictationHost,formMain);
			_dictationHost.Start();
		}

		///<summary>The open summary of a visit, null for none.</summary>
		public FrmDocumentDraft? FindVisitSummary(long patNum,DateTime dateVisit) {
			return _dictationHost.FindVisitSummary(patNum,dateVisit);
		}

		///<summary>The document's window as if this draft had come back.</summary>
		public static void SetWritten(DocumentDraft documentDraft,string text,string aftercare="") {
			void Set(string name,object? value) {
				typeof(DocumentDraft).GetProperty(name,FLAGS)!.SetValue(documentDraft,value);
			}
			Set(nameof(DocumentDraft.Main),DocumentDraftReader.FromText(text));
			Set(nameof(DocumentDraft.Aftercare),aftercare=="" ? null : DocumentDraftReader.FromText(aftercare));
			Set(nameof(DocumentDraft.State),DocumentDraftState.Written);
			((Action?)typeof(DocumentDraft).GetField(nameof(DocumentDraft.Changed),FLAGS)!.GetValue(documentDraft))?.Invoke();
		}

		public void Dispose() {
			_dictationHost.Dispose();
			_perioVoiceStage.Dispose();
			if(Directory.Exists(_folderOutbox)) {
				Directory.Delete(_folderOutbox,recursive:true);
			}
		}
	}
}
