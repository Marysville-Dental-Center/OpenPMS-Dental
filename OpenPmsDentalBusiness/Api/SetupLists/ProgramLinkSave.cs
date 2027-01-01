// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, sections 3.15 and 4): what a program link's setup window saves (the link, its settings and credentials for
// the practice and each clinic, its toolbar buttons, this computer's path, other processors' online payments), collected from the program's own row
// writers and sent to the OpenPMS API as one request (saveProgramLink).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using DbProgram=OpenPmsDentalBusiness.Program;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	///<summary>One save of one program link. The writers of program, programproperty and toolbutitem (Programs, ProgramProperties, ToolButItems) hand their
	///rows to the save that Run started on this thread, as writers do with a database transaction; one called on its own is a save of its own. Compared
	///with the caches, only what changed is sent, and a credential only when it is another one than the one stored.</summary>
	public sealed class ProgramLinkSave {
		///<summary>The save this thread is collecting, or null. Only Run sets it, for as long as its action runs.</summary>
		[ThreadStatic]
		private static ProgramLinkSave? _current;

		private static readonly ApiWhole _apiWhole=new ApiWhole(ApiOperations.GetProgramWhole,ApiOperations.SaveProgramLink,ApiOperations.DeleteProgram,
			nameof(DbProgram.ProgramNum),"program link");
		///<summary>The settings that turn a card processor's online payments on for a clinic: one processor may have them on, so another's save turns
		///them off.</summary>
		private static readonly HashSet<string> _hashSetOnlinePayments=new HashSet<string>(StringComparer.Ordinal) {
			PayConnect.ProgramProperties.PatientPortalPaymentsEnabled,ProgramProperties.PropertyDescs.EdgeExpress.IsOnlinePaymentsEnabled,
			PaySimple.PropertyDescs.PaySimpleIsOnlinePaymentsEnabled };

		private readonly DbProgram _program;
		///<summary>The link as the cache has it; null for a new one.</summary>
		private readonly DbProgram? _programOld;
		private readonly List<ProgramProperty> _listPropertiesOld;
		private readonly List<ToolButItem> _listToolButItemsOld;
		private readonly Dictionary<(string desc,long clinicNum),ProgramProperty> _dictProperties=new Dictionary<(string,long),ProgramProperty>();
		private readonly HashSet<long> _hashSetClinicNumsRemoved=new HashSet<long>();
		private readonly List<(long programNum,long clinicNum)> _listPaymentsOff=new List<(long,long)>();
		///<summary>The rows Update was given, which their window holds: refused, each has its stored value again, or Save pressed again would see no change.
		///</summary>
		private readonly List<ProgramProperty> _listRowsOfWindow=new List<ProgramProperty>();
		private readonly List<Action> _listActionsLog=new List<Action>();
		private List<ToolButItem>? _listToolButItems;
		private string? _pathOverride;
		private JsonObject? _jsonObjectPreferences;
		private DbProgram? _programNew;

		private ProgramLinkSave(DbProgram program) {
			_program=program;
			_programOld=program.ProgramNum==0 ? null : Programs.GetFirstOrDefault(x => x.ProgramNum==program.ProgramNum);
			_listPropertiesOld=program.ProgramNum==0 ? new List<ProgramProperty>() : ProgramProperties.GetWhere(x => x.ProgramNum==program.ProgramNum);
			_listToolButItemsOld=program.ProgramNum==0 ? new List<ToolButItem>() : ToolButItems.GetForProgram(program.ProgramNum);
		}

		#region Collecting
		///<summary>Runs the writes of one window's save of a program link. Routed, they are collected and sent as one request, whose refusal (ApiException)
		///leaves everything as it was; the caller refreshes the caches after it. Else they are the writes they always were. Returns whether the API saved it: it then
		///wrote the save's lines in the security log too, those of the link's own setup window, and none when nothing was changed and nothing had to be sent; false: the caller writes them.
		///funcConfirm: asks a question of the API's (its ConfirmReason) and returns whether the user answered Yes; a No throws ApiConfirmDeclinedException, with nothing saved. Null: a
		///question is a refusal. funcAskSecrets: asks for the passwords that a changed server needs again (SecretsAgain.Save).</summary>
		public static bool Run(DbProgram program,Action actionWrites,Func<ApiException,bool>? funcConfirm=null,Func<IReadOnlyList<SecretNeeded>,IReadOnlyList<string>?>? funcAskSecrets=null) {
			if(!ApiRouting.IsRouted(ApiArea.SetupLists)) {
				actionWrites();
				return false;
			}
			if(_current!=null) {
				throw new InvalidOperationException("A program link is being saved already.");
			}
			ProgramLinkSave programLinkSave=new ProgramLinkSave(program);
			_current=programLinkSave;
			try {
				actionWrites();
			}
			finally {
				_current=null;
			}
			try {
				programLinkSave.Send(funcConfirm,funcAskSecrets);
			}
			catch(ApiException) {
				foreach(ProgramProperty programProperty in programLinkSave._listRowsOfWindow) {
					ProgramProperty? programPropertyCached=ProgramProperties.GetFirstOrDefault(x => x.ProgramPropertyNum==programProperty.ProgramPropertyNum);
					if(programPropertyCached!=null) {
						programProperty.TakeValue(programPropertyCached);//also that it was not told
					}
				}
				throw;
			}
			programLinkSave._listActionsLog.ForEach(x => x());
			return true;
		}

		///<summary>The same for a writer that has the link's number alone.</summary>
		public static bool Run(long programNum,Action actionWrites,Func<ApiException,bool>? funcConfirm=null,Func<IReadOnlyList<SecretNeeded>,IReadOnlyList<string>?>? funcAskSecrets=null) {
			return Run(Programs.GetFirstOrDefault(x => x.ProgramNum==programNum)??new DbProgram { ProgramNum=programNum },actionWrites,funcConfirm,funcAskSecrets);
		}

		///<summary>Several writes that belong together, made where no window's save is collected: routed, one request. Returns whether the API writes their lines
		///in the security log, for Log: as Run does, and true for writes that a window's save collects, whose lines Log keeps until it is known.</summary>
		public static bool RunTogether(long programNum,Action actionWrites) {
			if(_current!=null || !SetupListsApi.IsOn()) {
				actionWrites();
				return _current!=null;
			}
			return Run(programNum,actionWrites);
		}

		///<summary>A line of the security log of a program link's save. Routed, the API writes with the save the lines of credentials and high security settings, and those
		///of a link's own setup window (isWrittenByApi), so they are not written here, also when nothing was changed and there is none; any other waits until the save it is part of
		///is done.</summary>
		public static void Log(Action actionLog,bool isWrittenByApi) {
			if(isWrittenByApi && SetupListsApi.IsOn()) {
				return;
			}
			if(_current!=null) {
				_current._listActionsLog.Add(actionLog);
				return;
			}
			actionLog();
		}

		///<summary>The preferences the window saves with its link, called among its writes. True: they go with the link, in one request, and the window only reads its caches again. False
		///(ProgramLinkPrefs.IsSentWithTheLink): nothing was done, and the window writes them itself once the link is saved.</summary>
		public static bool SavePreferences(ProgramLinkPreferences preferences) {
			if(_current==null || !ProgramLinkPrefs.IsSentWithTheLink()) {
				return false;
			}
			_current._jsonObjectPreferences=ProgramLinkPrefs.GetChanged(preferences);
			return true;
		}

		///<summary>Whether a window's save is being collected: what a writer reads back is then what it wrote.</summary>
		internal static bool IsCollecting => _current!=null;

		///<summary>For a routed writer of the link programNum: into the save being collected, or a save of its own.</summary>
		private static void Write(long programNum,Action<ProgramLinkSave> action) {
			if(_current!=null) {
				if(_current._program.ProgramNum!=programNum) {
					throw new InvalidOperationException("Another program link is being saved.");
				}
				action(_current);
				return;
			}
			DbProgram program=Programs.GetFirstOrDefault(x => x.ProgramNum==programNum)??new DbProgram { ProgramNum=programNum };
			Run(program,() => action(_current!));
		}

		///<summary>Programs.Insert and Programs.Update.</summary>
		internal static void SaveProgram(DbProgram program) {
			if(_current==null) {
				Run(program,() => SaveProgram(program));
				return;
			}
			Write(program.ProgramNum,x => x._programNew=program);
		}

		///<summary>ProgramProperties.Insert and Update: a setting, a credential, or (without a description) a computer's path.</summary>
		internal static void SaveProperty(ProgramProperty programProperty) {
			if(programProperty.ProgramPropertyNum!=0) {
				_current?._listRowsOfWindow.Add(programProperty);
			}
			if(_current!=null && _current._program.ProgramNum!=programProperty.ProgramNum && _hashSetOnlinePayments.Contains(programProperty.PropertyDesc)
				&& !PIn.Bool(programProperty.PropertyValue))
			{
				_current._listPaymentsOff.Add((programProperty.ProgramNum,programProperty.ClinicNum));
				return;
			}
			Write(programProperty.ProgramNum,x => x.Take(programProperty));
		}

		///<summary>ProgramProperties.SetProperty: every clinic's row of the setting. Returns how many there are.</summary>
		internal static long SaveForEveryClinic(long programNum,string desc,string value) {
			long count=0;
			Write(programNum,x => {
				foreach(ProgramProperty programProperty in x._listPropertiesOld.FindAll(y => y.PropertyDesc==desc)) {
					ProgramProperty programPropertyNew=programProperty.Copy();
					programPropertyNew.SetValueTyped(value);
					x.Take(programPropertyNew);
					count++;
				}
			});
			return count;
		}

		///<summary>ProgramProperties.Sync: the rows of these clinics as they are to be. A clinic left without any follows the practice again.</summary>
		internal static bool SaveList(List<ProgramProperty> listProgramProperties,long programNum,List<long> listClinicNums) {
			bool isChanged=false;
			Write(programNum,x => {
				listProgramProperties.ForEach(x.Take);
				foreach(IGrouping<long,ProgramProperty> grouping in x._listPropertiesOld.Where(y => y.PropertyDesc!="" && listClinicNums.Contains(y.ClinicNum))
					.GroupBy(y => y.ClinicNum))
				{
					List<string> listDescsNew=listProgramProperties.FindAll(y => y.ClinicNum==grouping.Key).ConvertAll(y => y.PropertyDesc);
					if(listDescsNew.Count==0 && grouping.Key!=0) {
						x._hashSetClinicNumsRemoved.Add(grouping.Key);
					}
					else if(grouping.Any(y => !listDescsNew.Contains(y.PropertyDesc))) {
						throw new InvalidOperationException("The OpenPMS API takes away a clinic's settings of a program link all together, not one of them.");
					}
				}
				isChanged=x._dictProperties.Count>0 || x._hashSetClinicNumsRemoved.Count>0;
			});
			return isChanged;
		}

		///<summary>ToolButItems.DeleteAllForProgram, Insert and Delete.</summary>
		internal static void ClearToolButItems(long programNum) {
			Write(programNum,x => x._listToolButItems=new List<ToolButItem>());
		}

		internal static void AddToolButItem(ToolButItem toolButItem) {
			Write(toolButItem.ProgramNum,x => (x._listToolButItems??=x._listToolButItemsOld.ToList()).Add(toolButItem));
		}

		internal static void DeleteToolButItem(ToolButItem toolButItem) {
			Write(toolButItem.ProgramNum,x => (x._listToolButItems??=x._listToolButItemsOld.ToList()).RemoveAll(y => y.ToolButItemNum==toolButItem.ToolButItemNum));
		}

		///<summary>While a save is collected: the row a writer would read from the database before it changes it, or a new one not stored yet.</summary>
		internal static ProgramProperty GetOrMake(long programNum,string desc,long clinicNum,string defaultValue,bool isMasked,bool isHighSecurity) {
			ProgramProperty? programProperty=null;
			_current!._dictProperties.TryGetValue((desc,clinicNum),out programProperty);
			programProperty??=_current._listPropertiesOld.Find(x => x.PropertyDesc==desc && x.ClinicNum==clinicNum);
			return programProperty?.Copy()??new ProgramProperty { ProgramNum=programNum,PropertyDesc=desc,PropertyValue=defaultValue,ComputerName="",ClinicNum=clinicNum,
				IsMasked=isMasked,IsHighSecurity=isHighSecurity };
		}

		private void Take(ProgramProperty programProperty) {
			if(string.IsNullOrEmpty(programProperty.PropertyDesc)) {//The path on one computer; the program only ever writes its own.
				_pathOverride=programProperty.PropertyValue??"";
				return;
			}
			_dictProperties[(programProperty.PropertyDesc,programProperty.ClinicNum)]=programProperty;
		}
		#endregion Collecting

		#region Sending
		///<summary>Returns false when nothing of the link differs from what is stored: nothing is sent then, or its window's preferences alone, for which the API writes no line in the
		///security log.</summary>
		private void Send(Func<ApiException,bool>? funcConfirm,Func<IReadOnlyList<SecretNeeded>,IReadOnlyList<string>?>? funcAskSecrets) {
			ApiSession apiSession=SetupListsApi.GetSession();
			ApiResponse<JsonObject>? apiResponseRead=_program.ProgramNum==0 ? null : SetupListsApi.Read(apiSession,_apiWhole,_program.ProgramNum);
			JsonObject jsonObjectBody=MakeBody(apiResponseRead?.Value);
			if(_jsonObjectPreferences!=null && _jsonObjectPreferences.Count>0) {
				jsonObjectBody[nameof(SaveProgramLinkRequest.Preferences)]=_jsonObjectPreferences;
			}
			if(jsonObjectBody.Count==0) {
				return;
			}
			jsonObjectBody[nameof(SaveProgramLinkRequest.ProgramNum)]=SetupListsApi.Key(_program.ProgramNum);
			//A new link keeps its key with the window's row, so Save pressed again after a lost answer does not add it twice. An existing one is read again.
			ApiKeptSave apiKeptSave=(_program.ProgramNum==0 ? apiSession.KeptSaves.Get(_program) : null)??new ApiKeptSave("","",jsonObjectBody);
			ApiResponse<JsonObject> apiResponse;
			List<string> listConfirmed=new List<string>();
			Dictionary<string,string> dictSecretsTyped=new Dictionary<string,string>(StringComparer.Ordinal);
			while(true) {
				ApiCall apiCall=new ApiCall(ApiOperations.SaveProgramLink) { Body=jsonObjectBody,IfMatch=apiResponseRead?.ETag,IsCreatingWithoutIfMatch=apiResponseRead==null };
				try {
					apiResponse=ApiRowAdapter<TableBase>.SendKept(apiSession,_program,apiKeptSave,apiCall);
					break;
				}
				catch(ApiPreconditionFailedException ex) {
					throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,_apiWhole.What);
				}
				catch(ApiException ex) when(ex.Code==SetupListCalls.CodeConfirmRequired && ex.ConfirmReason!="" && funcConfirm!=null && !listConfirmed.Contains(ex.ConfirmReason)) {
					if(!funcConfirm(ex)) {
						throw new ApiConfirmDeclinedException(ex);
					}
					listConfirmed.Add(ex.ConfirmReason);
					jsonObjectBody=jsonObjectBody.DeepClone().AsObject();
					jsonObjectBody["Confirm"]=new JsonArray(//by hand until the generated request has it; the reasons answered with Yes, as in the other saves
						listConfirmed.Select(x => (JsonNode?)x).ToArray());
					apiKeptSave=new ApiKeptSave("","",jsonObjectBody);//refused, so nothing was done with its key: the answered request is another one
				}
				catch(ApiException ex) when(SecretsAgain.CanAsk(ex,dictSecretsTyped,funcAskSecrets)) {
					SecretsAgain.Ask(ex,dictSecretsTyped,funcAskSecrets!);
					jsonObjectBody=jsonObjectBody.DeepClone().AsObject();
					foreach(SecretNeeded secretNeeded in ex.SecretsNeeded) {
						SetSecret(jsonObjectBody,secretNeeded,dictSecretsTyped[secretNeeded.Field]);
					}
					apiKeptSave=new ApiKeptSave("","",jsonObjectBody);
				}
			}
			long programNum=SetupListsApi.GetLong(apiResponse.Value![nameof(ProgramWhole.ProgramNum)]);
			if(programNum<=0) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.SaveProgramLink.OperationId,nameof(ProgramWhole.ProgramNum));
			}
			_program.ProgramNum=programNum;
			apiSession.KeptSaves.Forget(_program);
		}

		///<summary>A password typed again, beside what else the save changes. The clinic's own is sent also where the clinic uses the practice's.</summary>
		private static void SetSecret(JsonObject jsonObjectBody,SecretNeeded secretNeeded,string value) {
			JsonArray jsonArraySecrets=jsonObjectBody[nameof(SaveProgramLinkRequest.Secrets)] as JsonArray??new JsonArray();
			JsonNode? jsonNodeSecret=jsonArraySecrets.FirstOrDefault(x => (string?)x![nameof(ProgramSettingSave.PropertyDesc)]==secretNeeded.Name
				&& SetupListsApi.GetLong(x[nameof(ProgramSettingSave.ClinicNum)])==secretNeeded.ClinicNum);
			if(jsonNodeSecret==null) {
				jsonNodeSecret=new JsonObject { [nameof(ProgramSettingSave.PropertyDesc)]=secretNeeded.Name,[nameof(ProgramSettingSave.ClinicNum)]=secretNeeded.ClinicNum };
				jsonArraySecrets.Add(jsonNodeSecret);
			}
			jsonNodeSecret[nameof(ProgramSettingSave.Value)]=value;
			jsonObjectBody[nameof(SaveProgramLinkRequest.Secrets)]=jsonArraySecrets;
		}

		///<summary>What differs from the caches and is not what the API has already. Throws ApiPreconditionFailedException when the API has another value
		///than the cache for something that is changed here: someone else changed it since the window opened.</summary>
		private JsonObject MakeBody(JsonObject? jsonObjectServed) {
			JsonObject jsonObject=new JsonObject();
			if(_programNew!=null) {
				foreach((string name,Func<DbProgram,JsonNode> funcGet) in GetColumns()) {
					AddChanged(jsonObject,name,_programOld==null ? null : funcGet(_programOld),funcGet(_programNew),jsonObjectServed);
				}
			}
			if(_listToolButItems!=null) {
				AddToolBars(jsonObject);
			}
			if(_pathOverride!=null && _pathOverride!=(_listPropertiesOld.Find(IsThisComputersPath)?.PropertyValue??"")) {
				jsonObject[nameof(SaveProgramLinkRequest.PathOverride)]=new JsonObject {
					[nameof(SaveProgramLinkRequestPathOverride.ComputerName)]=ODEnvironment.MachineName.ToUpper(),
					[nameof(SaveProgramLinkRequestPathOverride.Path)]=SetupListsApi.Text(_pathOverride) };
			}
			JsonArray jsonArrayProperties=new JsonArray();
			JsonArray jsonArraySecrets=new JsonArray();
			foreach(ProgramProperty programProperty in _dictProperties.Values.Where(x => !_hashSetClinicNumsRemoved.Contains(x.ClinicNum))) {
				AddProperty(programProperty,jsonObjectServed,jsonArrayProperties,jsonArraySecrets);
			}
			AddList(jsonObject,nameof(SaveProgramLinkRequest.Properties),jsonArrayProperties);
			AddList(jsonObject,nameof(SaveProgramLinkRequest.Secrets),jsonArraySecrets);
			AddList(jsonObject,nameof(SaveProgramLinkRequest.RemoveClinicNums),SetupListsApi.Rows(_hashSetClinicNumsRemoved.OrderBy(x => x),x => JsonValue.Create(x)));
			AddList(jsonObject,nameof(SaveProgramLinkRequest.TurnOffOnlinePayments),SetupListsApi.Rows(_listPaymentsOff.Distinct(),x => new JsonObject {
				[nameof(SaveProgramLinkRequestTurnOffOnlinePaymentsItem.ProgramNum)]=x.programNum,
				[nameof(SaveProgramLinkRequestTurnOffOnlinePaymentsItem.ClinicNum)]=x.clinicNum }));
			return jsonObject;
		}

		private static IEnumerable<(string name,Func<DbProgram,JsonNode> funcGet)> GetColumns() {
			yield return (nameof(SaveProgramLinkRequest.ProgDesc),x => SetupListsApi.Text(x.ProgDesc));
			yield return (nameof(SaveProgramLinkRequest.Enabled),x => JsonValue.Create(x.Enabled));
			yield return (nameof(SaveProgramLinkRequest.Path),x => SetupListsApi.Text(x.Path));
			yield return (nameof(SaveProgramLinkRequest.CommandLine),x => SetupListsApi.Text(x.CommandLine));
			yield return (nameof(SaveProgramLinkRequest.Note),x => SetupListsApi.Text(x.Note));
			yield return (nameof(SaveProgramLinkRequest.PluginDllName),x => SetupListsApi.Text(x.PluginDllName));
			yield return (nameof(SaveProgramLinkRequest.ButtonImage),x => SetupListsApi.Text(x.ButtonImage));
			yield return (nameof(SaveProgramLinkRequest.FileTemplate),x => SetupListsApi.Text(x.FileTemplate));
			yield return (nameof(SaveProgramLinkRequest.FilePath),x => SetupListsApi.Text(x.FilePath));
		}

		private void AddChanged(JsonObject jsonObject,string name,JsonNode? jsonNodeOld,JsonNode jsonNodeNew,JsonObject? jsonObjectServed) {
			if(jsonNodeOld!=null && SetupListsApi.Holds(jsonNodeNew,jsonNodeOld)) {
				return;
			}
			if(jsonObjectServed!=null) {
				JsonNode? jsonNodeServed=SetupListsApi.GetServed(jsonObjectServed,name,jsonNodeNew);
				if(SetupListsApi.Holds(jsonNodeNew,jsonNodeServed)) {
					return;//Saved already.
				}
				if(!SetupListsApi.Holds(jsonNodeOld,jsonNodeServed)) {
					throw MakeChangedElsewhere();
				}
			}
			jsonObject[name]=jsonNodeNew;
		}

		private void AddToolBars(JsonObject jsonObject) {
			List<EnumToolBar> listToolBars=_listToolButItems!.Select(x => x.ToolBar).Distinct().OrderBy(x => x).ToList();
			string buttonText=_listToolButItems.Select(x => x.ButtonText).FirstOrDefault(x => !string.IsNullOrEmpty(x))??"";
			if(_programOld!=null && listToolBars.SequenceEqual(_listToolButItemsOld.Select(x => x.ToolBar).Distinct().OrderBy(x => x))
				&& _listToolButItemsOld.All(x => (x.ButtonText??"")==buttonText))
			{
				return;
			}
			jsonObject[nameof(SaveProgramLinkRequest.ToolBars)]=SetupListsApi.Rows(listToolBars,x => SetupListsApi.Name(x));
			jsonObject[nameof(SaveProgramLinkRequest.ButtonText)]=SetupListsApi.Text(buttonText);
		}

		private void AddProperty(ProgramProperty programProperty,JsonObject? jsonObjectServed,JsonArray jsonArrayProperties,JsonArray jsonArraySecrets) {
			ProgramProperty? programPropertyOld=_listPropertiesOld.Find(x => x.PropertyDesc==programProperty.PropertyDesc && x.ClinicNum==programProperty.ClinicNum);
			bool isFlagChanged=programPropertyOld!=null && programPropertyOld.IsHighSecurity!=programProperty.IsHighSecurity;
			bool isOldTold=programPropertyOld==null || programPropertyOld.IsValueTold();
			if(!isFlagChanged && !isOldTold && !programProperty.IsValueTold()) {
				return;//The API did not tell it, and nobody typed one: nothing of it is sent.
			}
			string value=GetPlain(programProperty.PropertyDesc,programProperty.PropertyValue);
			bool isValueChanged=programPropertyOld==null || !isOldTold || GetPlain(programProperty.PropertyDesc,programPropertyOld.PropertyValue)!=value;
			if(!isFlagChanged && !isValueChanged) {
				return;
			}
			List<JsonNode?> listServed=(jsonObjectServed?[nameof(ProgramWhole.Properties)] as JsonArray)?
				.Where(x => (string?)x?[nameof(ProgramSetting.PropertyDesc)]==programProperty.PropertyDesc).ToList()??new List<JsonNode?>();
			JsonNode? jsonNodeServed=listServed.Find(x => SetupListsApi.GetLong(x![nameof(ProgramSetting.ClinicNum)])==programProperty.ClinicNum);
			JsonObject jsonObjectProperty=new JsonObject {
				[nameof(ProgramSettingSave.PropertyDesc)]=programProperty.PropertyDesc,
				[nameof(ProgramSettingSave.ClinicNum)]=programProperty.ClinicNum,
				[nameof(ProgramSettingSave.Value)]=SetupListsApi.Text(value),
			};
			//The API says which settings are credentials; the program's own marks count for a row it does not have.
			bool isSecret=listServed.Count>0 ? listServed.Any(x => (bool?)x![nameof(ProgramSetting.IsMasked)]==true)
				: programProperty.IsMasked || ProgramProperties.IsStoredEncrypted(programProperty);
			if(isSecret) {
				if(isFlagChanged) {
					jsonObjectProperty[nameof(ProgramSettingSave.IsHighSecurity)]=programProperty.IsHighSecurity;
				}
				if(isValueChanged || isFlagChanged) {
					jsonArraySecrets.Add((JsonNode)jsonObjectProperty);
				}
				return;
			}
			string? valueServed=(string?)jsonNodeServed?[nameof(ProgramSetting.Value)];
			if(isValueChanged && !isFlagChanged && valueServed==value) {
				return;//Saved already.
			}
			if(jsonObjectServed!=null && isOldTold && (valueServed??"")!=(programPropertyOld?.PropertyValue??"") && valueServed!=value) {
				throw MakeChangedElsewhere();
			}
			if(isFlagChanged) {
				jsonObjectProperty[nameof(ProgramSettingSave.IsHighSecurity)]=programProperty.IsHighSecurity;
			}
			jsonArrayProperties.Add((JsonNode)jsonObjectProperty);
		}

		///<summary>The value as it was typed: the program's rows hold a credential encrypted, in one of two ways, and the API encrypts it itself.</summary>
		private string GetPlain(string desc,string? stored) {
			if(desc=="Password" && _program.ProgName==ProgramName.Xcharge.ToString()) {
				return string.IsNullOrEmpty(stored) ? "" : MiscUtils.Decrypt(stored);
			}
			return Secrets.TryDecrypt(stored)??"";
		}

		private static void AddList(JsonObject jsonObject,string name,JsonArray jsonArray) {
			if(jsonArray.Count>0) {
				jsonObject[name]=jsonArray;
			}
		}

		private static bool IsThisComputersPath(ProgramProperty programProperty) {
			return programProperty.PropertyDesc=="" && string.Equals(programProperty.ComputerName,ODEnvironment.MachineName,StringComparison.OrdinalIgnoreCase);
		}

		private static ApiPreconditionFailedException MakeChangedElsewhere() {
			return ApiRowAdapter<TableBase>.MakeChangedElsewhere(ApiOperations.SaveProgramLink,_apiWhole.What);
		}
		#endregion Sending

		#region Other saves of program links
		///<summary>deleteProgram: a link the practice added, with its buttons and settings.</summary>
		internal static void Delete(long programNum) {
			SetupListsApi.DeleteWhole(_apiWhole,programNum);
		}

		///<summary>Whether one Ensure is enough for a link: the API adds its settings with it, and the lists are the API's, so that nobody looks for each setting afterwards.</summary>
		public static bool IsLinkEnsuredWhole => SetupListsApi.IsOn() && ApiLists.IsOn();

		///<summary>ensureProgramLinks: the rows the program expects of this link, or of every link (null), added where they are missing. Returns whether
		///anything was. It is asked as windows open and the Chart checks something, so when the API cannot do it now that is logged and nothing stops:
		///the rows are added the next time.</summary>
		public static bool Ensure(ProgramName? programName) {
			try {
				ApiRouting.IsRouted(ApiArea.SetupLists);//refuses when the API cannot be used
				ProgramLinksEnsured programLinksEnsured=SetupListsApi.GetSession().Send<ProgramLinksEnsured>(new ApiCall(ApiOperations.EnsureProgramLinks) {
					Body=new EnsureProgramLinksRequest { ProgNames=programName==null ? null : new List<string> { programName.Value.ToString() } } }).Value!;
				return programLinksEnsured.Changed.Count>0;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-2: the program links' rows were not checked: "+ex.ToLogLine());
				return false;
			}
		}

		///<summary>setProgramLinkHiddenClinics: of the clinics the user may use, those the link's button is hidden for.
		///listClinicNumsShown: those that the window opened with. funcReadStored: those that are stored now; a clinic that somebody else hid or showed meanwhile stays so.</summary>
		public static void SaveHiddenClinics(long programNum,List<long> listClinicNumsHidden,List<long> listClinicNumsShown,Func<IEnumerable<long>> funcReadStored) {
			JsonObject ToBody(IEnumerable<long> enumerableClinicNums) => new JsonObject {
				[nameof(SetProgramLinkHiddenClinicsRequest.ClinicNums)]=new JsonArray(enumerableClinicNums.Distinct().Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()) };
			ChangedWhole.Save(ApiOperations.SetProgramLinkHiddenClinics,"program link",ToBody(listClinicNumsHidden),ToBody(listClinicNumsShown),() => ToBody(funcReadStored()),
				x => SetupListsApi.GetSession().Send<ApiEmpty>(new ApiCall(ApiOperations.SetProgramLinkHiddenClinics) { PathValues=SetupListsApi.PathOf(_apiWhole,programNum),Body=x }));
		}

		///<summary>copyProgramPropertiesToClinics: PayConnect's and X-Charge's settings, for the clinics that have none. Returns whether any was copied.
		///</summary>
		internal static bool CopyToClinics(List<long> listClinicNums) {
			return SetupListsApi.GetSession().Send<ProgramLinksEnsured>(new ApiCall(ApiOperations.CopyProgramPropertiesToClinics) {
				Body=new CopyProgramPropertiesToClinicsRequest { ClinicNums=listClinicNums } }).Value!.Changed.Count>0;
		}

		///<summary>rotateProgramLinkSecret: a refresh token its vendor replaced; expiresUtc: until when it is good, which any user's call stores with it (the same token as
		///valueOld and valueNew: that alone). False when another computer was first.</summary>
		public static bool RotateSecret(long programNum,string desc,string valueOld,string valueNew,DateTime? expiresUtc=null) {
			try {
				SetupListsApi.GetSession().Send<ApiEmpty>(new ApiCall(ApiOperations.RotateProgramLinkSecret) { PathValues=SetupListsApi.PathOf(_apiWhole,programNum),
					Body=new RotateProgramLinkSecretRequest { PropertyDesc=desc,ValueOld=valueOld,ValueNew=valueNew,
						RefreshTokenExpires=expiresUtc==null ? (DateTimeOffset?)null : new DateTimeOffset(DateTime.SpecifyKind(expiresUtc.Value,DateTimeKind.Utc)) } });
				return true;
			}
			catch(ApiException ex) when(ex.Status==409 && !ex.IsRecordBusy) {
				return false;
			}
		}

		///<summary>setProviderErxEnabled, by the provider's national provider ID.</summary>
		internal static void SetProviderErxEnabled(string nationalProviderID,bool isEnabled,ErxOption erxOption) {
			SetupListsApi.GetSession().Send<JsonObject>(new ApiCall(ApiOperations.SetProviderErxEnabled) {
				Body=new SetProviderErxEnabledRequest { NationalProviderID=nationalProviderID,IsEnabled=isEnabled,ErxType=erxOption.ToString() } });
		}
		#endregion Other saves of program links
	}
}
