// SCRIBE-1d (docs/specs/scribe-1-dictation.md, section 8): what Setup > Chart > Dictation needs from the program: the microphones, a recorder and the buttons of
// this computer (OpenPmsDental\Dictation, given as the interfaces of DictationHardware), this computer's settings, the API's parts, the practice's
// providers and users, and the user's permissions. DictationSetupL fills it; the gallery and the tests pass fictional values.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;

namespace OpenPmsDental {
	public sealed class DictationSetupWindowData {
		///<summary>The Speech part of the settings catalog; its FuncIsAuthorized says whether the user holds Security Admin.</summary>
		public ApiSettingsWindowData Settings { get; set; }=new ApiSettingsWindowData();
		///<summary>The other parts the API keeps; null in the gallery (Show... gives them).</summary>
		public DictationSetupClient? Client { get; set; }
		///<summary>Every provider by name, the hidden ones marked.</summary>
		public List<ApiSettingChoice> ListProviders { get; set; }=new List<ApiSettingChoice>();
		public List<ApiSettingChoice> ListUsers { get; set; }=new List<ApiSettingChoice>();
		///<summary>Off the UI thread.</summary>
		public Func<List<DictationMicrophone>> FuncGetMicrophones { get; set; }=() => new List<DictationMicrophone>();
		///<summary>A new recorder for each test.</summary>
		public Func<IDictationRecorder>? FuncMakeRecorder { get; set; }
		///<summary>Why the microphone is not to be tested now (a visit is being recorded), "" when it can be.</summary>
		public Func<string> FuncTestProblem { get; set; }=() => "";
		///<summary>The buttons of this computer's devices: the program's one source (a second one hears nothing). Used on the UI thread. Not disposed
		///here. Null: "Press the button" is not offered.</summary>
		public IDictationButtonSource? ButtonSource { get; set; }
		///<summary>Called on the UI thread after a save, and when the window closes, for the program to read dictation's setup again
		///(DictationHost.ReadSetupAgain).</summary>
		public Action ActionSetupChanged { get; set; }=() => { };
		///<summary>This computer's settings and whether Dictate is held; read and saved off the UI thread.</summary>
		public Func<DictationComputerSettings> FuncLoadComputer { get; set; }=() => new DictationComputerSettings();
		public Action<DictationComputerSettings> ActionSaveComputer { get; set; }=x => { };
		public Func<bool> FuncGetIsHoldToTalk { get; set; }=() => false;
		public Action<bool> ActionSetIsHoldToTalk { get; set; }=x => { };
		///<summary>SCRIBE-3: what the user sees first of a text to check; read and saved off the UI thread.</summary>
		public Func<DictationView> FuncGetShowFirst { get; set; }=() => DictationView.AsDictated;
		public Action<DictationView> ActionSetShowFirst { get; set; }=x => { };
		///<summary>Asks Yes or No in a box over the window; the tests answer for it.</summary>
		public Func<FrmODBase,string,bool> FuncConfirm { get; set; }=(frmODBase,text) => MsgBox.Show(frmODBase,MsgBoxButtons.YesNo,text);
		///<summary>Whether a file can be made and deleted in the dictation folder from this computer: "" or why not. Off the UI thread.</summary>
		public Func<DictationFolder,string> FuncTestFolder { get; set; }=x => x.GetTestProblem();
		///<summary>Plays a WAV and returns at once; disposing what it gives stops it. Off the UI thread.</summary>
		public Func<byte[],IDisposable> FuncPlay { get; set; }=x => new DictationTestPlayback(x);

		///<summary>SCRIBE-2b: the page Words as the practice is now, read off the UI thread.</summary>
		public Func<WorkCodeTable> FuncReadWords { get; set; }=() => WorkCodeTable.Create(ConditionCodes.Load(),WorkCodeChoices.LoadFindingCode());
		///<summary>Saves it, off the UI thread; an ApplicationException is shown.</summary>
		public Action<WorkCodeTable> ActionSaveWords { get; set; }=x => x.Save();
		///<summary>Whether the user holds the Setup permission, which the page's changes need.</summary>
		public Func<bool> FuncCanChangeWords { get; set; }=() => Security.IsAuthorized(EnumPermType.Setup,suppressMessage:true);
		///<summary>The practice's procedure code list to pick from, a blocking window: procedurecode.CodeNum, 0 when nothing was picked. Null: not offered.</summary>
		public Func<long>? FuncPickProcedureCode { get; set; }

		public bool CanChangePractice {
			get {
				return Settings.FuncIsAuthorized(EnumPermType.SecurityAdmin);
			}
		}

		///<summary>The OpenPMS API of this computer, the signed-in user, the practice's records and this computer's settings; null without an API
		///address. The caller adds the microphones, the recorder and the buttons.</summary>
		public static DictationSetupWindowData? ForThisComputer() {
			ApiSettingsWindowData? apiSettingsWindowData=ApiSettingsWindowData.ForThisComputer();
			if(apiSettingsWindowData==null) {
				return null;
			}
			long userNum=Security.CurUser?.UserNum??0;
			long generationSignIn=ApiConnection.GetGenerationSignIn();//a save still on its way at a log off is never made as the next user
			DictationSetupWindowData dictationSetupWindowData=new DictationSetupWindowData();
			dictationSetupWindowData.Settings=apiSettingsWindowData;
			dictationSetupWindowData.Client=new DictationSetupClient(() => ApiConnection.GetSession(generationSignIn),ApiConnection.ETags,
				apiSettingsWindowData.Address);
			dictationSetupWindowData.ListProviders=Providers.GetDeepCopy().Select(x => new ApiSettingChoice(x.ProvNum,x.Abbr+" - "+x.LName+", "+x.FName,
				x.IsHidden)).ToList();
			dictationSetupWindowData.ListUsers=Userods.GetDeepCopy().OrderBy(x => x.UserName,StringComparer.CurrentCultureIgnoreCase)
				.Select(x => new ApiSettingChoice(x.UserNum,x.UserName,x.IsHidden)).ToList();
			dictationSetupWindowData.FuncLoadComputer=DictationComputerSettings.Load;
			dictationSetupWindowData.ActionSaveComputer=x => x.Save();
			dictationSetupWindowData.FuncGetIsHoldToTalk=() => DictationComputerSettings.GetIsHoldToTalk(userNum);
			dictationSetupWindowData.ActionSetIsHoldToTalk=x => DictationComputerSettings.SetIsHoldToTalk(userNum,x);
			dictationSetupWindowData.FuncGetShowFirst=() => DictationComputerSettings.GetDraftChoice(userNum).View;
			dictationSetupWindowData.ActionSetShowFirst=x => DictationComputerSettings.SetShowFirst(userNum,x);
			return dictationSetupWindowData;
		}
	}

	///<summary>Test's playback through Windows' default sound device, from memory.</summary>
	public sealed class DictationTestPlayback:IDisposable {
		private readonly MemoryStream _memoryStream;
		private readonly SoundPlayer _soundPlayer;

		///<summary>Starts it. Throws InvalidOperationException when the bytes are no sound Windows plays.</summary>
		public DictationTestPlayback(byte[] bytes) {
			_memoryStream=new MemoryStream(bytes,writable:false);
			_soundPlayer=new SoundPlayer(_memoryStream);
			try {
				_soundPlayer.Play();
			}
			catch(InvalidOperationException) {
				Dispose();
				throw;
			}
		}

		public void Dispose() {
			_soundPlayer.Stop();
			_soundPlayer.Dispose();
			_memoryStream.Dispose();
		}
	}
}
