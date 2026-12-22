// SCRIBE-8: what the tests of recorded visits share, over the dictation rig (DictationTestKit): the appointments, the practice's settings, the patient's
// answers, a flow at each state, the files a crash would leave, a recorder that writes a long recording in a moment, and a note as the API answers it.
// Synthetic data only: silence or noise, fictional patients.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	public sealed class VisitRig:IDisposable {
		public const long AptNum=77;
		public const long TypeNum=5;
		public const long PatNum=DictationRig.PatNum;
		public const long PatNumOther=13;
		public const int ConsentVersion=3;
		public const string PatientName="Xaviera Recognisable";
		public const string ConsentText="We would like to record this visit.";
		public const string Announcement="This visit is being recorded so that we can write your note.";
		public const string ResumeLine="We are recording again.";
		public DictationRig Rig { get; }=new DictationRig();
		public Dictionary<long,VisitAppointment> DictAppointments { get; }=new Dictionary<long,VisitAppointment>();
		public VisitSettings Settings { get; set; }=MakeSettings();
		public Func<VisitSettings>? FuncReadSettings { get; set; }
		public bool IsDatabaseDown { get; set; }
		public string OtherRecording { get; set; }="";
		public long BytesFree { get; set; }=100L<<30;
		public int CountActivity { get; private set; }
		private readonly string _folderVisits;
		private int _countCrashes;

		public VisitRig(bool isAgreed=true) {
			_folderVisits=Path.Combine(Rig.FolderTemp,"visits");
			SetAppointment();
			Rig.Fake.ConsentVersion=ConsentVersion;
			Rig.Fake.HashSetAmbientTypes.Add(TypeNum);
			Rig.Fake.DictAppointments[AptNum]=(TypeNum,PatNum);
			if(isAgreed) {
				Rig.Fake.AddConsent(PatNum,true,ConsentVersion);
			}
		}

		public DateTime Today {
			get {
				return Rig.Clock.GetLocalNow().Date;
			}
		}

		public static VisitSettings MakeSettings(string consentText=ConsentText,int consentVersion=ConsentVersion,string announcement=Announcement,bool isOn=true,
			bool areDraftsOn=true,long typeNum=TypeNum,int maxMinutes=60)
		{
			return VisitSettings.ForTests(consentText,consentVersion,announcement,new[] { typeNum },isOn,areDraftsOn,ResumeLine,maxMinutes);
		}

		public void SetAppointment(ApptStatus apptStatus=ApptStatus.Scheduled,int daysFromToday=0,int hour=9,long patNum=PatNum,long typeNum=TypeNum) {
			DictAppointments[AptNum]=new VisitAppointment(AptNum,patNum,typeNum,Today.AddDays(daysFromToday).AddHours(hour),apptStatus);
		}

		public VisitOutbox MakeOutbox(long userNum=DictationRig.UserNum,string api="api.example.com",string folder="") {
			return new VisitOutbox(folder=="" ? _folderVisits : folder,api,userNum,Rig.Clock,Rig.ListLog.Add);
		}

		public VisitFlowOptions MakeOptions(Func<IDictationRecorder>? funcRecorder=null,VisitOutbox? visitOutbox=null,SpeechSetup? speechSetup=null) {
			return new VisitFlowOptions(PatNum,AptNum,speechSetup??SpeechSetup.ForTests(Rig.MakeFolder(),areDraftsOn:true,visitSettings:Settings),Rig.Client,
				visitOutbox??MakeOutbox(),funcRecorder??Rig.MakeRecorder,() => InBackground(() => (FuncReadSettings??(() => Settings))()),ReadAppointment)
			{
				PatientName=PatientName,PatNumSelected=PatNum,FuncOtherRecording=() => OtherRecording,FuncBytesFree=() => InBackground(() => BytesFree),
				FuncUserName=x => InBackground(() => x==9 ? "Jane" : ""),FuncPrompt=() => InBackground(() => Rig.Prompt),TimeProvider=Rig.Clock,
				ActionBackground=Rig.InBackground,ActionInvoke=Rig.OnUi,ActionLog=Rig.ListLog.Add,ActionActivity=() => CountActivity++,
			};
		}

		private VisitAppointment? ReadAppointment(long aptNum) {
			return InBackground(() => {
				if(IsDatabaseDown) {
					throw new InvalidOperationException("The database's message, with "+PatientName+" in it.");
				}
				return DictAppointments.GetValueOrDefault(aptNum);
			});
		}

		private T InBackground<T>(Func<T> func) {
			Assert.IsTrue(Rig.IsInBackground,"Read off the UI thread.");
			return func();
		}

		public VisitRecordingFlow MakeFlow(VisitFlowOptions? visitFlowOptions=null) {
			VisitRecordingFlow visitRecordingFlow=new VisitRecordingFlow(visitFlowOptions??MakeOptions());
			visitRecordingFlow.Changed+=() => Assert.IsFalse(Rig.IsInBackground,"Changed comes on the UI thread.");
			return visitRecordingFlow;
		}

		///<summary>It records, and "Did everyone agree?" is not answered.</summary>
		public VisitRecordingFlow MakeAnnouncing(VisitFlowOptions? visitFlowOptions=null) {
			VisitRecordingFlow visitRecordingFlow=MakeFlow(visitFlowOptions);
			visitRecordingFlow.Start("");
			Assert.AreEqual(VisitFlowState.Announcing,visitRecordingFlow.State,visitRecordingFlow.StatusText);
			return visitRecordingFlow;
		}

		public VisitRecordingFlow MakeRecording(VisitFlowOptions? visitFlowOptions=null) {
			VisitRecordingFlow visitRecordingFlow=MakeAnnouncing(visitFlowOptions);
			visitRecordingFlow.AnswerEveryoneAgreed(true);
			Assert.AreEqual(VisitFlowState.Recording,visitRecordingFlow.State,visitRecordingFlow.StatusText);
			return visitRecordingFlow;
		}

		///<summary>One that could not be sent: the dictation folder is not there.</summary>
		public VisitRecordingFlow MakeNotSent() {
			VisitRecordingFlow visitRecordingFlow=MakeRecording();
			Directory.Delete(Rig.FolderShare,recursive:true);
			visitRecordingFlow.Stop();
			Assert.AreEqual(VisitFlowState.NotSent,visitRecordingFlow.State,visitRecordingFlow.StatusText);
			Directory.CreateDirectory(Rig.FolderShare);
			return visitRecordingFlow;
		}

		///<summary>Time passes and the program ticks. The sound goes on unless isSilent.</summary>
		public void Pass(VisitRecordingFlow visitRecordingFlow,TimeSpan timeSpan,bool isSilent=false) {
			TimeSpan timeSpanStep=TimeSpan.FromSeconds(5);
			for(TimeSpan passed=TimeSpan.Zero;passed<timeSpan;passed+=timeSpanStep) {
				Rig.Clock.Advance(timeSpanStep);
				FakeDictationRecorder? fakeDictationRecorder=Rig.ListRecorders.LastOrDefault();
				if(fakeDictationRecorder!=null && fakeDictationRecorder.IsRecording && !fakeDictationRecorder.IsPaused) {
					fakeDictationRecorder.Elapsed+=timeSpanStep;
					fakeDictationRecorder.RaiseLevel(isSilent ? 0 : 0.1f);
				}
				visitRecordingFlow.Tick();
			}
		}

		///<summary>The files here but for the locks, which hold nothing and go with their window.</summary>
		public string[] GetFiles() {
			return !Directory.Exists(_folderVisits) ? Array.Empty<string>() : Directory.GetFiles(_folderVisits).Where(x => Path.GetExtension(x)!=".lock").ToArray();
		}

		///<summary>What a crash or a power loss now would leave: the outbox of the next start over a copy of the files, which nothing holds.</summary>
		public VisitOutbox Crash() {
			string folder=Path.Combine(Rig.FolderTemp,"crash"+(++_countCrashes).ToString(System.Globalization.CultureInfo.InvariantCulture));
			Directory.CreateDirectory(folder);
			foreach(string path in GetFiles()) {
				File.Copy(path,Path.Combine(folder,Path.GetFileName(path)));
			}
			return MakeOutbox(folder:folder);
		}

		///<summary>Nothing of a recording is left: not here, not in the dictation folder, and the API was never told of one.</summary>
		public void AssertNothingKept(string message="") {
			Assert.AreEqual(0,GetFiles().Length,"On this computer. "+message);
			Assert.AreEqual(0,Rig.GetShareFiles().Length,"In the dictation folder. "+message);
			Assert.IsFalse(Rig.Fake.ListJobs.Any(x => !SpeechJobStates.IsClosed(x.State)),"A job. "+message);
			Assert.AreEqual(0,MakeOutbox().GetUnsent().Count,"Offered. "+message);
		}

		public void Dispose() {
			Rig.Dispose();
		}
	}

	///<summary>Writes a recording of any length at once: noise, so that no part of it is like another.</summary>
	public sealed class LongRecorder:IDictationRecorder {
		private readonly TimeSpan _length;
		private string _path="";
		#pragma warning disable CS0067//it is a whole recording from the start
		public event Action<float>? LevelChanged;
		public event Action<short[]>? SamplesRecorded;
		public event Action<DictationRecording>? EndedEarly;
		#pragma warning restore CS0067
		public TimeSpan Elapsed { get; set; }
		public bool IsRecording { get; private set; }
		public bool IsPaused { get; private set; }

		public LongRecorder(TimeSpan length) {
			_length=length;
		}

		public static void Write(string path,TimeSpan length) {
			using PcmWavFile pcmWavFile=PcmWavFile.Create(path);
			Random random=new Random(8);
			short[] samples=new short[PcmWavFile.SampleRate];
			for(int second=0;second<(int)length.TotalSeconds;second++) {
				random.NextBytes(System.Runtime.InteropServices.MemoryMarshal.AsBytes(samples.AsSpan()));
				pcmWavFile.Write(samples);
			}
			pcmWavFile.Close();
		}

		public string Start(string deviceId,string filePath) {
			_path=filePath;
			IsRecording=true;
			Write(filePath,_length);
			return "";
		}

		public void Pause() {
			IsPaused=true;
		}

		public void Resume() {
			IsPaused=false;
		}

		public DictationRecording Stop() {
			IsRecording=false;
			return new DictationRecording { FilePath=_path,Length=_length,End=DictationRecorderEnd.Stopped };
		}

		public void Cancel() {
			IsRecording=false;
			File.Delete(_path);
		}

		public void Dispose() {
		}
	}

	public static class VisitNoteKit {
		public const string Said="My upper left tooth hurts when I chew. It started two weeks ago after a cold drink. We see a crack in number 14 and the options are a crown, "
			+"D2740, for 1200 dollars. Will it hurt? How long does it take?";

		public static JsonObject Sentence(string section,string text,params string[] arrayQuotes) {
			JsonObject jsonObject=DraftKit.Sentence(Said,text,arrayQuotes);
			jsonObject["Section"]=section;
			return jsonObject;
		}

		///<summary>A note as the API gives it: the sentences, and each section's text of them.</summary>
		public static JsonObject Note(string[] arrayQuestions,params JsonObject[] arraySentences) {
			JsonNode? Join(string section) {
				List<string?> listTexts=arraySentences.Where(x => (string?)x["Section"]==section).Select(x => (string?)x["Text"]).ToList();
				return listTexts.Count==0 ? null : string.Join(" ",listTexts);
			}
			return new JsonObject { ["Complaint"]=Join("Complaint"),["History"]=Join("History"),["FindingsDiscussed"]=Join("FindingsDiscussed"),
				["PlanDiscussed"]=Join("PlanDiscussed"),
				["PatientQuestions"]=new JsonArray(arraySentences.Where(x => (string?)x["Section"]=="PatientQuestions").Select(x => (JsonNode)(string)x["Text"]!).ToArray()),
				["Sentences"]=new JsonArray(arraySentences),["Questions"]=new JsonArray(arrayQuestions.Select(x => (JsonNode)x).ToArray()) };
		}

		///<summary>The language model at work on Said: one sentence of the plan is not in the conversation, and there is no history but a complaint.</summary>
		public static JsonObject Example() {
			return Note(new[] { "Was a radiograph taken?" },
				Sentence("Complaint","Pain in the upper left when chewing.","My upper left tooth hurts when I chew"),
				Sentence("Complaint","It began two weeks ago.","It started two weeks ago"),
				Sentence("FindingsDiscussed","A crack in #14 was shown to the patient.","We see a crack in number 14"),
				Sentence("PlanDiscussed","A crown (D2740) was discussed.","the options are a crown"),
				Sentence("PlanDiscussed","The patient chose the crown.","I choose the crown"),
				Sentence("PatientQuestions","Will it hurt?","Will it hurt?"),
				Sentence("PatientQuestions","How long does it take?","How long does it take?"));
		}
	}
}
