// MA-ROUTE-PREFS (docs/specs/api-preferences.md, sections 5 and 6.1; docs/port-notes/MA-ROUTE-PREFS.md): the preferences through the OpenPMS API's savePreferences. Every
// writer of a preference (Prefs.Update..., PrefC.UpsertRaw, ForkSettings.Save) comes here; a window collects its whole Save into one request (Run).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using CodeBase;
using DataConnectionBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PreferencesArea {
	///<summary>The preferences as a window showed them: made with the window (a field), before it is filled. Its save then sends only what the user changed, each with the value
	///shown. Empty while the area is off.</summary>
	public sealed class PrefsShown {
		private readonly Dictionary<string,string> _dictValues;

		public PrefsShown() {
			_dictValues=PreferenceSave.IsOn() ? Prefs.GetValuesCached() : new Dictionary<string,string>(StringComparer.Ordinal);
		}

		///<summary>The value shown, null when the preference had no row.</summary>
		internal string? Get(string prefName) {
			return _dictValues.TryGetValue(prefName,out string? value) ? value : null;
		}

		///<summary>After a save, or when the other computer's value stays: what the window shows from now on.</summary>
		internal void Set(string prefName,string value) {
			_dictValues[prefName]=value;
		}
	}

	///<summary>Which preferences go to the API, and the one request a save is. Every save throws ApiException when it is refused or the API is away; nothing is then written.
	///</summary>
	public static class PreferenceSave {
		public const string CODE_CHANGED_ELSEWHERE="changed_elsewhere";
		///<summary>How often a save asks again when yet another computer changes the same preference between the answer and the next try.</summary>
		private const int COUNT_ASKED_MAX=3;
		///<summary>1: the last writer of preferences on this computer was the API, which told the other computers; 0: it was the program, or nobody since the last signal.</summary>
		private static int _isSignalledByApi;
		///<summary>How often the program wrote a preference itself while the area is on.</summary>
		private static int _countDirectWrites;
		[ThreadStatic]
		private static Collected? _collected;
		private static readonly object _lockKept=new object();
		///<summary>Preferences the program sets with nobody signed in yet, or with no one's choice at its start (KeepUntilSignIn): sent when a user is signed in.</summary>
		private static readonly Dictionary<string,Item> _dictKept=new Dictionary<string,Item>(StringComparer.Ordinal);

		///<summary>True in a program that writes other databases than the one its API serves (Central Manager): it writes directly, as before.</summary>
		public static bool IsOtherProgram { get; set; }

		///<summary>Tests only: reads the preferences again, in place of the database.</summary>
		public static Action? ActionReadAgainOverride { get; set; }

		///<summary>Tests of the windows only, which have a database and no API: gets the request's body and answers, or throws the refusal.</summary>
		public static Func<JsonObject,PreferencesSaved>? FuncAnswerOverride { get; set; }

		///<summary>Tests only: runs what is sent in the background.</summary>
		public static Action<Action>? ActionRunInBackgroundOverride { get; set; }

		#region Which way
		///<summary>Whether this build of the program saves its settings through the API, answered without the API: for a window that opens, and for what is not a save. False on
		///a Middle Tier client, whose server saves.</summary>
		public static bool IsOn() {
			if(IsOtherProgram || RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return false;
			}
			return ApiRouting.FuncIsRoutedOverride!=null ? ApiRouting.FuncIsRoutedOverride(ApiArea.Preferences) : ApiRouting.AreasInThisBuild.Contains(ApiArea.Preferences);
		}

		///<summary>Whether a write of this preference goes through savePreferences. Asked first by every writer; a writer that is told no writes the row itself.</summary>
		public static bool IsRouted(string prefName) {
			if(!IsOn()) {
				return false;
			}
			if(IsApis(prefName)) {
				return true;
			}
			NoteDirectWrite();
			return false;
		}

		///<summary>Whether the API saves this preference, for what goes with a save (its line in the security log, what follows from it) and is then not the program's.</summary>
		public static bool IsApis(string prefName) {
			return IsOn() && PreferenceKeys.GetWay(prefName)==PreferenceWay.SavePreferences;
		}

		///<summary>True while a window's save is collected (Run).</summary>
		public static bool IsCollecting {
			get {
				return _collected!=null;
			}
		}

		///<summary>The program writes a preference or a setting of its own directly: it has to tell the other computers itself.</summary>
		public static void NoteDirectWrite() {
			Interlocked.Increment(ref _countDirectWrites);
			Interlocked.Exchange(ref _isSignalledByApi,0);
		}

		///<summary>For the program's own signal of preferences: whether the API has already told the other computers. Each save is asked once.</summary>
		public static bool IsSignalSentByApi() {
			return Interlocked.Exchange(ref _isSignalledByApi,0)==1 && IsOn();
		}
		#endregion Which way

		#region Saves
		///<summary>Saves one preference, or adds it to the save that is collected. valueNew: as it is stored. funcIsSame: whether a stored value is the new one, as the
		///preference's Update compares them. Returns true when it is changed (collected: when it differs from what the window showed).</summary>
		public static bool Set(string prefName,string valueNew,Func<string,bool> funcIsSame) {
			Collected? collected=_collected;
			if(!Prefs.IsValueKnown(prefName)) {
				return SetNotKnown(collected,prefName,valueNew,funcIsSame);
			}
			string? valueStored=PrefC.GetRawFilled(prefName,null);
			if(collected==null) {
				if(valueStored!=null && funcIsSame(valueStored)) {
					return false;
				}
				Collected collectedOne=new Collected(null);
				collectedOne.ListItems.Add(new Item(prefName,ToApiValue(prefName,valueNew),valueStored,funcIsSame));
				Send(collectedOne,new object(),null);
				return true;
			}
			collected.ListItems.RemoveAll(x => x.PrefName==prefName);//the last value of one save counts
			string? valueShown=collected.PrefsShown_==null ? valueStored : collected.PrefsShown_.Get(prefName);
			if(valueShown!=null && funcIsSame(valueShown)) {
				return false;//not changed here: whatever is stored now stays
			}
			if(valueStored!=null && funcIsSame(valueStored)) {
				return false;//another computer chose the same
			}
			collected.ListItems.Add(new Item(prefName,ToApiValue(prefName,valueNew),valueShown,funcIsSame));
			return true;
		}

		///<summary>Set for a preference that came without its value (it holds a credential, or this user has no right to it): the window showed none. An empty one is not what somebody typed, and what the practice
		///has stays. Anything else was typed; it is sent without saying what was there.</summary>
		private static bool SetNotKnown(Collected? collected,string prefName,string valueNew,Func<string,bool> funcIsSame) {
			collected?.ListItems.RemoveAll(x => x.PrefName==prefName);
			if(valueNew=="") {
				return false;
			}
			AddNotKnown(collected,new Item(prefName,ToApiValue(prefName,valueNew),null,funcIsSame));
			return true;
		}

		///<summary>Set for a preference that came without its value and that the window asked for by itself (PreferenceReads.Get): valueShown goes along, as with any other that is no credential, since the API refuses
		///the whole save without it and compares it with what is stored now. An emptied box is a change here.</summary>
		internal static bool SetShown(string prefName,string valueNew,string valueShown) {
			Collected? collected=_collected;
			collected?.ListItems.RemoveAll(x => x.PrefName==prefName);
			if(valueNew==valueShown) {
				return false;
			}
			AddNotKnown(collected,new Item(prefName,ToApiValue(prefName,valueNew),valueShown,x => x==valueNew));
			return true;
		}

		private static void AddNotKnown(Collected? collected,Item item) {
			item.IsValueOldKnown=false;
			Collected collectedTo=collected??new Collected(null);
			collectedTo.ListItems.Add(item);
			if(collected==null) {
				Send(collectedTo,new object(),null);
			}
		}

		///<summary>Takes the value away, also of a preference that came without it: for a button that says so, as Set takes an empty box for a value that is not told.</summary>
		public static void Clear(string prefName) {
			Collected? collected=_collected;
			collected?.ListItems.RemoveAll(x => x.PrefName==prefName);
			Collected collectedTo=collected??new Collected(null);
			collectedTo.ListItems.Add(new Item(prefName,ToApiValue(prefName,""),null,x => x=="") { IsValueOldKnown=false });
			if(collected==null) {
				Send(collectedTo,new object(),null);
			}
		}

		///<summary>Set for a preference that is compared as text.</summary>
		public static bool SetText(string prefName,string valueNew) {
			return Set(prefName,valueNew,x => x==valueNew);
		}

		///<summary>While a save is collected: adds settings of the program's own (forksetting) to it, for ForkSettings.Save. logPrefix names, in a question, a setting
		///that ForkSettingKeys has no name for. Returns the keys that change.</summary>
		internal static List<string> CollectProgramSettings(List<ForkSetting> listSettings,string logPrefix) {
			List<string> listKeys=new List<string>();
			foreach(ForkSetting forkSetting in listSettings) {
				bool isValueOldKnown=ForkSettings.IsValueKnown(forkSetting.SettingKey);
				string? valueOld=isValueOldKnown ? ForkSettings.GetCachedOrDefault(forkSetting.SettingKey,null) : null;
				_collected!.ListSettings.RemoveAll(x => string.Equals(x.PrefName,forkSetting.SettingKey,StringComparison.OrdinalIgnoreCase));
				if(isValueOldKnown && valueOld==forkSetting.SettingValue) {
					continue;
				}
				string valueNew=forkSetting.SettingValue;
				_collected.ListSettings.Add(new Item(forkSetting.SettingKey,valueNew,valueOld,x => x==valueNew,
					ForkSettingKeys.Find(forkSetting.SettingKey)?.DisplayName??logPrefix+": "+forkSetting.SettingKey) { IsValueOldKnown=isValueOldKnown });
				listKeys.Add(forkSetting.SettingKey);
			}
			return listKeys;
		}

		///<summary>Runs funcSave, a window's own save, and sends every preference it saves as one request. While the area is off it only runs it. prefsShown: what the window
		///showed; null: what this computer has now (a window that knows itself what the user changed, or a click). saved: the window, by which a save that got no answer
		///is sent again as it was. funcIsMine: asked when another computer changed preferences the user changed as well, with their words; true saves the user's, false keeps
		///the other computer's; null: the refusal stands. False when funcSave returned false: nothing is sent. funcAskSignIns: the sign-ins of the electronic statements' service, asked for when its address
		///is changed (SecretsAgain): null is Cancel, and ApiConfirmDeclinedException is thrown with nothing saved.</summary>
		public static bool Run(PrefsShown? prefsShown,object saved,Func<bool> funcSave,Func<List<string>,bool>? funcIsMine,Func<IReadOnlyList<EbillSignIn>?>? funcAskSignIns=null) {
			if(!IsOn() || _collected!=null) {
				return funcSave();
			}
			Collected collected=new Collected(prefsShown);
			_collected=collected;
			try {
				if(!funcSave()) {
					return false;
				}
			}
			finally {
				_collected=null;
			}
			Send(collected,saved,funcIsMine,funcAskSignIns);
			bool isSent=collected.ListItems.Count+collected.ListSettings.Count>0;
			int countDirectWrites=_countDirectWrites;
			void NoteSignalledByApi() {//for each that would signal the preferences: the API has done it for this save
				if(isSent && countDirectWrites==_countDirectWrites) {
					Interlocked.Exchange(ref _isSignalledByApi,1);
				}
			}
			foreach(Action action in collected.ListActionsAfter) {
				NoteSignalledByApi();
				action();
			}
			NoteSignalledByApi();//the window signals as it closes
			if(collected.IsStoredValueReplaced) {
				collected.ListActionsReplaced.ForEach(x => x());
			}
			return true;
		}

		///<summary>For what may only happen once the save is done (a signal, a row that stays with the program): at once, or after the request of the save that is collected.
		///</summary>
		public static void AfterSaved(Action action) {
			if(_collected==null) {
				action();
				return;
			}
			_collected.ListActionsAfter.Add(action);
		}

		///<summary>While a save is collected: what is done after it when a setting that came without its value (IsValueOldKnown) took the place of another one. Else nothing.</summary>
		public static void AfterStoredValueReplaced(Action action) {
			_collected?.ListActionsReplaced.Add(action);
		}
		#endregion Saves

		#region With nobody signed in
		///<summary>For a preference the program sets at its start or as a user signs in, with no one's choice: this computer uses it from now on, and it is sent, in the
		///background, once a user is signed in, as that user. Never throws and never waits: a program whose API is away starts and works, and sets it again at its next
		///start. False while the area is off: the caller writes it as before.</summary>
		public static bool KeepUntilSignIn(PrefName prefName,string value) {
			if(!IsOn()) {
				return false;
			}
			string name=prefName.ToString();
			lock(_lockKept) {
				string? valueOld=_dictKept.TryGetValue(name,out Item? itemKept) ? itemKept.ValueOld : PrefC.GetRawOrDefault(name,null);
				_dictKept[name]=new Item(name,ToApiValue(name,value),valueOld,x => x==value);
			}
			Prefs.UpdateValueForKey(new Pref { PrefName=name,ValueString=value });
			if(Security.IsUserLoggedIn) {
				SendKept();
			}
			return true;
		}

		///<summary>A user is signed in now: sends what was kept.</summary>
		public static void SendKept() {
			List<Item> listItems;
			lock(_lockKept) {
				listItems=_dictKept.Values.ToList();
				_dictKept.Clear();
			}
			if(listItems.Count==0 || !IsOn()) {
				return;
			}
			void SendEach() {
				foreach(Item item in listItems) {//each by itself: one that is refused does not stop the others
					try {
						Collected collected=new Collected(null);
						collected.ListItems.Add(item);
						Send(collected,new object(),null);
					}
					catch(ApiException ex) {
						ApiLog.Write("A setting the program keeps by itself was not saved ("+item.PrefName+"). "+ex.ToLogLine());
					}
				}
			}
			if(ActionRunInBackgroundOverride!=null) {
				ActionRunInBackgroundOverride(SendEach);
				return;
			}
			System.Threading.Tasks.Task.Run(SendEach);
		}
		#endregion With nobody signed in

		#region The request
		private static void Send(Collected collected,object saved,Func<List<string>,bool>? funcIsMine,Func<IReadOnlyList<EbillSignIn>?>? funcAskSignIns=null) {
			for(int i=0;collected.ListItems.Count+collected.ListSettings.Count>0;i++) {
				try {
					TakeSaved(collected,Send(MakeBody(collected),saved));
					return;
				}
				catch(ApiException ex) when(ex.Status==409 && ex.Code==CODE_CHANGED_ELSEWHERE && funcIsMine!=null && i<COUNT_ASKED_MAX) {
					if(!TakeConflicts(collected,funcIsMine)) {
						throw;
					}
				}
				catch(ApiException ex) when(funcAskSignIns!=null && collected.ListSignIns==null && ex.SecretsNeeded.Any(x => x.Field==SecretsAgain.FIELD_EBILL_SIGN_INS)) {
					collected.ListSignIns=funcAskSignIns()??throw new ApiConfirmDeclinedException(ex);
				}
			}
		}

		private static PreferencesSaved Send(JsonObject jsonObjectBody,object saved) {
			if(FuncAnswerOverride!=null) {
				return FuncAnswerOverride(jsonObjectBody);
			}
			ApiRouting.IsRouted(ApiArea.Preferences);//throws when the API cannot be used
			ApiSession apiSession=SetupListCalls.GetSession();
			string signature=jsonObjectBody.ToJsonString();
			ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(saved);
			if(apiKeptSave==null || apiKeptSave.Signature!=signature) {
				apiKeptSave=new ApiKeptSave(signature,"",jsonObjectBody);
			}
			ApiResponse<PreferencesSaved> apiResponse=ApiKeptSaves.Send<PreferencesSaved>(apiSession,saved,apiKeptSave,
				new ApiCall(ApiOperations.SavePreferences) { Body=apiKeptSave.Body });
			apiSession.KeptSaves.Forget(saved);
			return apiResponse.Value!;
		}

		///<summary>What another computer changed: read again, asked for all of it at once. False when nothing here is different, so that the refusal is shown.</summary>
		private static bool TakeConflicts(Collected collected,Func<List<string>,bool> funcIsMine) {
			ReadAgain();
			List<(List<Item> list,Item item,string? valueNow)> listConflicts=new List<(List<Item>,Item,string?)>();
			foreach(Item item in collected.ListItems.Where(x => x.IsValueOldKnown)) {
				listConflicts.Add((collected.ListItems,item,PrefC.GetRawFilled(item.PrefName,null)));
			}
			foreach(Item item in collected.ListSettings.Where(x => x.IsValueOldKnown)) {
				listConflicts.Add((collected.ListSettings,item,ForkSettings.GetCachedOrDefault(item.PrefName,null)));
			}
			listConflicts.RemoveAll(x => x.valueNow==x.item.ValueOld || (x.valueNow!=null && x.item.FuncIsSame(x.valueNow)));
			if(listConflicts.Count==0) {
				return false;
			}
			bool isMine=funcIsMine(listConflicts.Select(x => x.item.Words??PreferenceKeys.GetWords(x.item.PrefName)).ToList());
			foreach((List<Item> list,Item item,string? valueNow) in listConflicts) {
				if(isMine) {
					item.ValueOld=valueNow;
					continue;
				}
				list.Remove(item);
				if(list==collected.ListItems && valueNow!=null) {
					collected.PrefsShown_?.Set(item.PrefName,valueNow);
				}
			}
			return true;
		}

		private static JsonObject MakeBody(Collected collected) {
			JsonObject jsonObject=new JsonObject();
			if(collected.ListItems.Count>0) {
				JsonArray jsonArray=new JsonArray();
				foreach(Item item in collected.ListItems) {
					JsonObject jsonObjectItem=new JsonObject { [nameof(SavePreferencesRequestItemsItem.PrefName)]=item.PrefName,
						[nameof(SavePreferencesRequestItemsItem.ValueString)]=item.ValueNew };
					if(!item.IsSecret && (item.IsValueOldKnown || item.ValueOld!=null)) {//the value a credential had is never sent
						jsonObjectItem[nameof(SavePreferencesRequestItemsItem.ValueOld)]=item.ValueOld;//null says that there was no row
					}
					jsonArray.Add(jsonObjectItem);
				}
				jsonObject[nameof(SavePreferencesRequest.Items)]=jsonArray;
			}
			if(collected.ListSettings.Count>0) {
				JsonArray jsonArray=new JsonArray();
				foreach(Item item in collected.ListSettings) {
					JsonObject jsonObjectItem=new JsonObject { [nameof(SavePreferencesRequestProgramSettingsItem.SettingKey)]=item.PrefName,
						[nameof(SavePreferencesRequestProgramSettingsItem.SettingValue)]=item.ValueNew };
					if(item.IsValueOldKnown) {//left out for the two of DentalXChange, which are not told; null says that there was none
						jsonObjectItem[nameof(SavePreferencesRequestProgramSettingsItem.ValueOld)]=item.ValueOld;
					}
					jsonArray.Add(jsonObjectItem);
				}
				jsonObject[nameof(SavePreferencesRequest.ProgramSettings)]=jsonArray;
			}
			if(collected.ListSignIns!=null) {
				jsonObject[nameof(SavePreferencesRequest.EbillSignIns)]=new JsonArray(collected.ListSignIns.Select(x => (JsonNode)new JsonObject {
					[nameof(EbillSignIn.EbillNum)]=x.EbillNum,[nameof(EbillSignIn.UserName)]=x.UserName,[nameof(EbillSignIn.Password)]=x.Password }).ToArray());
			}
			return jsonObject;
		}

		///<summary>Saved: this computer has what was sent and what followed from it, then reads the preferences again.</summary>
		private static void TakeSaved(Collected collected,PreferencesSaved preferencesSaved) {
			Interlocked.Exchange(ref _isSignalledByApi,1);
			collected.IsStoredValueReplaced=preferencesSaved.StoredValueReplaced==true;
			Dictionary<string,string> dictValues=collected.ListItems.ToDictionary(x => x.PrefName,x => x.ValueNew,StringComparer.Ordinal);
			foreach(PreferencesSavedChangedItem preferencesSavedChangedItem in preferencesSaved.Changed.Where(x => x.ValueString!=null)) {
				dictValues[preferencesSavedChangedItem.PrefName]=preferencesSavedChangedItem.ValueString!;
			}
			foreach(KeyValuePair<string,string> pair in dictValues) {
				Prefs.UpdateValueForKey(new Pref { PrefName=pair.Key,ValueString=pair.Value });
				collected.PrefsShown_?.Set(pair.Key,pair.Value);
			}
			ForkSettings.TakeSaved(collected.ListSettings.Select(x => new ForkSetting { SettingKey=x.PrefName,SettingValue=x.ValueNew }).ToList());
			try {
				ReadAgain();
			}
			catch(Exception ex) {//saved all the same, and the values above are known; a database message can quote values
				ApiLog.Write("The preferences could not be read again after they were saved: "+ex.GetType().Name);
			}
		}

		private static void ReadAgain() {
			if(ActionReadAgainOverride!=null) {
				ActionReadAgainOverride();
				return;
			}
			if(DataConnection.HasDatabaseConnection) {
				Prefs.RefreshCache();//the program's own settings (forksetting) with them, at their next use
			}
		}

		private static readonly Regex s_regexPlainNumber=new Regex(@"^-?[0-9]+(\.[0-9]+)?$",RegexOptions.CultureInvariant);

		///<summary>The value as savePreferences takes it: a plain number with a point in every culture (never "1,000"), a date without a time.</summary>
		internal static string ToApiValue(string prefName,string value) {
			PreferenceKey? preferenceKey=PreferenceKeys.Find(prefName);
			if(preferenceKey?.Type=="double" && !s_regexPlainNumber.IsMatch(value)) {//a plain number stays as it is, whatever a point means in this culture
				return PrefC.ToStoredDouble(value);
			}
			const string midnight=" 00:00:00";
			if(preferenceKey?.Type=="date" && !preferenceKey.Notes.Contains("date and time") && value.EndsWith(midnight,StringComparison.Ordinal)) {
				return value.Substring(0,value.Length-midnight.Length);
			}
			return value;
		}
		#endregion The request

		///<summary>One preference, or one setting of the program's own, of a save.</summary>
		private sealed class Item {
			public string PrefName { get; }
			public string ValueNew { get; }
			public string? ValueOld { get; set; }
			///<summary>False: the value that was there is not in memory (Prefs.IsValueKnown). ValueOld is then what the window had asked for by itself, or null.</summary>
			public bool IsValueOldKnown { get; set; }=true;
			public Func<string,bool> FuncIsSame { get; }
			///<summary>What a question calls it; null: a preference's words of the list (PreferenceKeys).</summary>
			public string? Words { get; }
			public bool IsSecret {
				get {
					return PreferenceKeys.Find(PrefName)?.Type=="secret";
				}
			}

			public Item(string prefName,string valueNew,string? valueOld,Func<string,bool> funcIsSame,string? words=null) {
				PrefName=prefName;
				ValueNew=valueNew;
				ValueOld=valueOld;
				FuncIsSame=funcIsSame;
				Words=words;
			}
		}

		///<summary>A save that is collected.</summary>
		private sealed class Collected {
			public PrefsShown? PrefsShown_ { get; }
			public List<Item> ListItems { get; }=new List<Item>();
			public List<Item> ListSettings { get; }=new List<Item>();
			public List<Action> ListActionsAfter { get; }=new List<Action>();
			public List<Action> ListActionsReplaced { get; }=new List<Action>();
			public bool IsStoredValueReplaced { get; set; }
			public IReadOnlyList<EbillSignIn>? ListSignIns { get; set; }

			public Collected(PrefsShown? prefsShown) {
				PrefsShown_=prefsShown;
			}
		}
	}
}
