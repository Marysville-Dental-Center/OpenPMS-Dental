// MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, sections 3.4 and 7): a workstation through the OpenPMS API: its row and heartbeat, its printers and its
// settings. What the program writes on its own (the heartbeat, a zoom, a dock position) goes in the background, is not counted as the user's activity, and
// never stops work: a failure is logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class ApiWorkstations {
		///<summary>How long the program waits, closing, for its last heartbeat and its last settings: no longer than a user would.</summary>
		public static readonly TimeSpan TimeoutClosing=TimeSpan.FromSeconds(5);

		#region The workstation
		///<summary>The heartbeat with the computer's certificate alone, as the specification allows: a computer at its log-on window runs too, and is counted.</summary>
		private static readonly ApiOperation _apiOperationHeartbeat=new ApiOperation(ApiOperations.RecordComputerHeartbeat.OperationId,ApiOperations.RecordComputerHeartbeat.Method,
			ApiOperations.RecordComputerHeartbeat.PathTemplate,ApiOperations.RecordComputerHeartbeat.Since,needsToken:false,
			ApiOperations.RecordComputerHeartbeat.TakesIdempotencyKey,ApiOperations.RecordComputerHeartbeat.RequiresIfMatch,ApiOperations.RecordComputerHeartbeat.Permission,
			ApiOperations.RecordComputerHeartbeat.TypeRequest,ApiOperations.RecordComputerHeartbeat.TypeResponse);

		///<summary>Adds the workstation when it is new and says that it runs; isStopping: that it no longer does. A new remote-desktop client takes the printers of
		///the computer it runs on (hostName).</summary>
		public static void RecordHeartbeat(string computerName,string hostName,bool isStopping=false) {
			SendHeartbeat(computerName,hostName,isStopping);
		}

		///<summary>READS-L5: RecordHeartbeat with its answer: whether the programs of this workstation were told to close. imagesNotTaken: the images on this computer that are not in the charts (ImagesNotTaken); null:
		///nothing is said of them. dictKept: what else is kept here (KeptOnComputerCounter.Make), by the member's name.</summary>
		public static ApiResponse<ComputerHeartbeat> SendHeartbeat(string computerName,string hostName,bool isStopping=false,RecordComputerHeartbeatRequestImagesNotTaken? imagesNotTaken=null,
			Dictionary<string,JsonNode>? dictKept=null)
		{
			RecordComputerHeartbeatRequest recordComputerHeartbeatRequest=new RecordComputerHeartbeatRequest { CompName=computerName,ImagesNotTaken=imagesNotTaken };
			if(isStopping) {
				recordComputerHeartbeatRequest.Stopping=true;
			}
			else if(!string.Equals(computerName,hostName,StringComparison.OrdinalIgnoreCase)) {
				recordComputerHeartbeatRequest.CopyPrintersFrom=hostName;
			}
			//Always. Without it the API takes this for an older program, which writes claims itself, and closes the claims area (docs/specs/legacy-claims-sending.md, section 12, 6). By the version it also knows
			//whether this computer's program still imports a new eForm's answers by itself.
			recordComputerHeartbeatRequest.ProgramVersion=ApiSession.GetClientVersion();
			object body=recordComputerHeartbeatRequest;
			if(dictKept!=null && dictKept.Count>0) {
				JsonObject jsonObjectBody=Procs.ProcedureCalls.ToBody(recordComputerHeartbeatRequest);
				foreach(KeyValuePair<string,JsonNode> keyValuePair in dictKept) {
					jsonObjectBody[keyValuePair.Key]=keyValuePair.Value;
				}
				body=jsonObjectBody;
			}
			ApiTransport apiTransport=ApiRows.FuncGetSessionOverride!=null ? ApiRows.FuncGetSessionOverride().Transport : ApiConnection.GetTransport();
			return apiTransport.Send<ComputerHeartbeat>(new ApiCall(_apiOperationHeartbeat) { Body=body,IsBackground=true,
				Timeout=isStopping ? TimeoutClosing : (TimeSpan?)null });
		}

		///<summary>Whether recordComputerHeartbeat takes ImagesNotTaken: a server that doesn't would refuse the whole heartbeat.</summary>
		public static bool IsImagesNotTakenServed(SystemCapabilities systemCapabilities) {
			return ApiRouting.IsFeatureServed(systemCapabilities,"/computers","ImagesNotTaken");
		}

		///<summary>Tells the other workstations to close and clears their heartbeats; logged.</summary>
		public static void ShutDownOthers(string computerName) {
			SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.ClearComputerHeartbeats) { Body=new ClearComputerHeartbeatsRequest { ExceptCompName=computerName } });
		}

		///<summary>READS-L5: the open sessions of all staff, whoever is signed in on which computer: for Shutdown Workstations. The last used first.</summary>
		public static List<AuthSession> GetStaffSessions() {
			const int limit=200;
			Dictionary<long,AuthSession> dictSessions=new Dictionary<long,AuthSession>();
			for(int offset=0;offset<limit*50;offset+=limit) {
				AuthSessionList authSessionList=SetupListCalls.Send<AuthSessionList>(new ApiCall(ApiOperations.ListAuthSessions) { Query=new List<KeyValuePair<string,string>> {
					new KeyValuePair<string,string>("Kind","Staff"),new KeyValuePair<string,string>("State","Active"),
					new KeyValuePair<string,string>("Limit",limit.ToString(System.Globalization.CultureInfo.InvariantCulture)),
					new KeyValuePair<string,string>("Offset",offset.ToString(System.Globalization.CultureInfo.InvariantCulture)) } }).Value!;
				foreach(AuthSession authSession in authSessionList.Items) {
					dictSessions[authSession.SessionNum]=authSession;
				}
				if(authSessionList.Next==null || authSessionList.Items.Count==0) {
					break;
				}
			}
			return dictSessions.Values.OrderByDescending(x => x.DateTimeLastUsed??x.DateTimeStart).ToList();
		}

		///<summary>READS-L5: tells the programs of these sessions to close, each with some seconds to save; the API logs it.</summary>
		public static void CloseSessions(List<long> listSessionNums) {
			SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.CloseWorkstationSessions) { Body=new CloseWorkstationSessionsRequest { SessionNums=listSessionNums } });
		}

		///<summary>With its printers.</summary>
		public static void DeleteComputer(long computerNum) {
			SetupListCalls.Delete(ApiOperations.GetComputer,ApiOperations.DeleteComputer,"ComputerNum",computerNum);
		}
		#endregion The workstation

		#region Printers
		public static void SetPrinter(PrintSituation printSituation,string computerName,string printerName,bool displayPrompt,bool isVirtual,string fileExtension) {
			SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.SetPrinter) { Body=new SetPrinterRequest { CompName=computerName,PrintSit=printSituation.ToString(),
				PrinterName=printerName??"",DisplayPrompt=displayPrompt,IsVirtualPrinter=isVirtual,FileExtension=fileExtension??"" } });
		}

		///<summary>Turns the simple interface on, which clears every workstation's printers and gives this one the default sent, or off; with its preference.
		///</summary>
		public static void UseSimplePrinterSetup(bool isSimple,string computerName,string printerName,bool isVirtual,string fileExtension) {
			SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.UseSimplePrinterSetup) { Body=new UseSimplePrinterSetupRequest { IsSimple=isSimple,CompName=computerName,
				PrinterName=printerName??"",IsVirtualPrinter=isVirtual,FileExtension=fileExtension??"" } });
		}
		#endregion Printers

		#region Settings (computerpref)
		///<summary>Adds the workstation's settings, or gets those it has: the columns of computerPref are then what is stored.</summary>
		public static void CreateSettings(ComputerPref computerPref) {
			ApiRowTable apiRowTable=ApiRowTables.Get(typeof(ComputerPref));
			ApiResponse<JsonObject> apiResponse=SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.CreateComputerPref) {
				Body=GetColumns(computerPref,null,ApiRowUse.Create),IsBackground=true });
			TableBase rowStored=ApiRowValues.FromJson(apiRowTable,apiResponse.Value!,ApiOperations.CreateComputerPref.OperationId);
			foreach(ApiRowField apiRowField in apiRowTable.Fields) {
				apiRowField.FieldInfo.SetValue(computerPref,apiRowField.GetValue(rowStored));
			}
		}

		///<summary>Saves the columns that differ from computerPrefOld, whatever another computer changed in the others. Returns the row as it is stored now, with what
		///another computer changed in it; null when nothing differs. computerPrefWaited: the settings as they were when an earlier save did not get through. What differed then already, and was changed elsewhere
		///since, is not saved: the other one is newer.</summary>
		public static ComputerPref? UpdateSettings(ComputerPref computerPref,ComputerPref computerPrefOld,bool isBackground,ComputerPref? computerPrefWaited=null) {
			JsonObject jsonObjectBody=GetColumns(computerPref,computerPrefOld,ApiRowUse.Update);
			if(jsonObjectBody.Count==0) {
				return null;
			}
			Dictionary<string,long> dictPath=SetupListCalls.Path("ComputerPrefNum",computerPref.ComputerPrefNum);
			for(int i=0;true;i++) {
				ApiResponse<JsonObject> apiResponse=SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.GetComputerPref) { PathValues=dictPath,IsBackground=isBackground });
				ComputerPref computerPrefNow=(ComputerPref)ApiRowValues.FromJson(ApiRowTables.Get(typeof(ComputerPref)),apiResponse.Value!,ApiOperations.GetComputerPref.OperationId);
				if(computerPrefWaited!=null) {
					JsonObject jsonObjectWaited=GetColumns(computerPrefWaited,computerPrefOld,ApiRowUse.Update);
					foreach(string column in GetColumns(computerPrefNow,computerPrefOld,ApiRowUse.Update).Select(x => x.Key).ToList()) {
						if(jsonObjectWaited.ContainsKey(column) && jsonObjectBody.ContainsKey(column) && JsonNode.DeepEquals(jsonObjectBody[column],jsonObjectWaited[column])) {
							jsonObjectBody.Remove(column);
						}
					}
					if(jsonObjectBody.Count==0) {
						return computerPrefNow;
					}
				}
				try {
					apiResponse=SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.UpdateComputerPref) { PathValues=dictPath,Body=jsonObjectBody,IfMatch=apiResponse.ETag,
						IsBackground=isBackground });
					return (ComputerPref)ApiRowValues.FromJson(ApiRowTables.Get(typeof(ComputerPref)),apiResponse.Value!,ApiOperations.UpdateComputerPref.OperationId);
				}
				catch(ApiPreconditionFailedException) when(i==0) {
					//Another column changed between the read and the save: only ours is written, so it is read again, once.
				}
			}
		}

		///<summary>Puts into computerPref what is stored in each column it did not change since it was sent.</summary>
		public static void TakeStored(ComputerPref computerPref,ComputerPref computerPrefSent,ComputerPref computerPrefStored) {
			foreach(ApiRowField apiRowField in ApiRowTables.Get(typeof(ComputerPref)).Fields) {
				if(Equals(apiRowField.GetValue(computerPref),apiRowField.GetValue(computerPrefSent))) {
					apiRowField.FieldInfo.SetValue(computerPref,apiRowField.GetValue(computerPrefStored));
				}
			}
		}

		private static JsonObject GetColumns(ComputerPref computerPref,ComputerPref? computerPrefOld,ApiRowUse apiRowUse) {
			ApiRowTable apiRowTable=ApiRowTables.Get(typeof(ComputerPref));
			JsonObject jsonObjectNew=ApiRowValues.ToJson(apiRowTable,computerPref);
			JsonObject? jsonObjectOld=computerPrefOld==null ? null : ApiRowValues.ToJson(apiRowTable,computerPrefOld);
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowColumn apiRowColumn in apiRowTable.Columns) {
				if(apiRowColumn.Uses.HasFlag(apiRowUse)
					&& (jsonObjectOld==null || !JsonNode.DeepEquals(jsonObjectNew[apiRowColumn.Name],jsonObjectOld[apiRowColumn.Name])))
				{
					jsonObject[apiRowColumn.Name]=jsonObjectNew[apiRowColumn.Name]?.DeepClone();
				}
			}
			return jsonObject;
		}

		///<summary>Another workstation's older tooth chart from its next start; logged.</summary>
		public static void SimplifyGraphics(long computerPrefNum) {
			SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.SimplifyComputerGraphics) { PathValues=SetupListCalls.Path("ComputerPrefNum",computerPrefNum) });
		}

		///<summary>Logged.</summary>
		public static void ResetZoom(long computerPrefNum) {
			SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.ResetComputerZoom) { PathValues=SetupListCalls.Path("ComputerPrefNum",computerPrefNum) });
		}
		#endregion Settings (computerpref)
	}

	///<summary>This workstation's own settings on their way to the API: a change returns at once, one save runs at a time, and the last value of each column wins.
	///What cannot be saved now (nobody signed in, the API away or in trouble) stays here and goes with the next change or heartbeat; what the API refuses is logged and
	///dropped. Thread-safe.</summary>
	public sealed class WorkstationSettingsQueue {
		private readonly object _lock=new object();
		private readonly Action<Action> _actionStartWorker;
		private readonly Action<ComputerPref,ComputerPref>? _actionSaved;
		///<summary>As the API has them; null until something was read or saved.</summary>
		private ComputerPref? _computerPrefStored;
		///<summary>As this computer has them now; null when nothing waits.</summary>
		private ComputerPref? _computerPrefWanted;
		///<summary>What waited when a save did not get through (UpdateSettings); null when none is late.</summary>
		private ComputerPref? _computerPrefWaited;
		///<summary>What the one that saved _computerPrefWanted had as stored (Save).</summary>
		private ComputerPref? _computerPrefWantedOld;
		///<summary>The columns in which the last save found another computer's value, and left it.</summary>
		private readonly Dictionary<ApiRowField,object?> _dictFromElsewhere=new Dictionary<ApiRowField,object?>();
		private bool _isRunning;

		///<summary>actionStartWorker is for the tests (default: a thread-pool thread). actionSaved is told of each save, on the thread that made it: the settings as this
		///computer had them, and the row as it is stored now.</summary>
		public WorkstationSettingsQueue(Action<Action>? actionStartWorker=null,Action<ComputerPref,ComputerPref>? actionSaved=null) {
			_actionStartWorker=actionStartWorker??(action => System.Threading.Tasks.Task.Run(action));
			_actionSaved=actionSaved;
		}

		///<summary>Queues computerPref as it is now. computerPrefOld is what was stored when this computer read it, which counts for the first save, and for a column that another computer changed since
		///(UseWhatIsKnown); one without a key is not stored yet and is added.</summary>
		public void Save(ComputerPref computerPref,ComputerPref computerPrefOld) {
			lock(_lock) {
				_computerPrefStored??=computerPrefOld.Copy();
				_computerPrefWanted=computerPref.Copy();
				_computerPrefWantedOld=computerPrefOld.Copy();
			}
			Start();
		}

		///<summary>A window (Graphics) saved itself what differs between the two: that is stored now, and what waits here is not older than it.</summary>
		public void NoteStored(ComputerPref computerPref,ComputerPref computerPrefOld) {
			lock(_lock) {
				_computerPrefStored??=computerPrefOld.Copy();
				_computerPrefStored.ComputerPrefNum=computerPref.ComputerPrefNum;
				foreach(ApiRowField apiRowField in ApiRowTables.Get(typeof(ComputerPref)).Fields) {
					object? value=apiRowField.GetValue(computerPref);
					if(Equals(value,apiRowField.GetValue(computerPrefOld))) {
						continue;
					}
					apiRowField.FieldInfo.SetValue(_computerPrefStored,value);
					_dictFromElsewhere.Remove(apiRowField);
					if(_computerPrefWanted!=null) {
						apiRowField.FieldInfo.SetValue(_computerPrefWanted,value);
					}
				}
			}
		}

		///<summary>_computerPrefStored has the values of this computer's last save, also in a column that another computer has changed since: a change made here without knowing of that one does not undo it. Once this computer
		///knows the other value, what is set here is newer, also when it is the value from before again. Call it in the lock.</summary>
		private void UseWhatIsKnown() {
			if(_computerPrefWantedOld==null) {
				return;
			}
			foreach((ApiRowField apiRowField,object? value) in _dictFromElsewhere) {
				if(Equals(apiRowField.GetValue(_computerPrefWantedOld),value)) {
					apiRowField.FieldInfo.SetValue(_computerPrefStored,value);
				}
			}
		}

		///<summary>After a save. computerPrefNow: the row as it is stored now. Call it in the lock.</summary>
		private void NoteFromElsewhere(ComputerPref computerPrefSent,ComputerPref computerPrefNow) {
			foreach(ApiRowField apiRowField in ApiRowTables.Get(typeof(ComputerPref)).Fields) {
				object? value=apiRowField.GetValue(computerPrefNow);
				if(Equals(value,apiRowField.GetValue(computerPrefSent))) {
					_dictFromElsewhere.Remove(apiRowField);
				}
				else {
					_dictFromElsewhere[apiRowField]=value;
				}
			}
		}

		///<summary>Tries again what waits, if anything does.</summary>
		public void Retry() {
			Start();
		}

		private void Start() {
			lock(_lock) {
				if(_isRunning || _computerPrefWanted==null) {
					return;
				}
				_isRunning=true;
			}
			_actionStartWorker(Run);
		}

		private void Run() {
			while(true) {
				ComputerPref computerPrefWanted;
				ComputerPref computerPrefStored;
				ComputerPref? computerPrefWaited;
				lock(_lock) {
					if(_computerPrefWanted==null) {
						_isRunning=false;
						System.Threading.Monitor.PulseAll(_lock);
						return;
					}
					UseWhatIsKnown();
					computerPrefWanted=_computerPrefWanted;
					computerPrefStored=_computerPrefStored!.Copy();
					computerPrefWaited=_computerPrefWaited;
				}
				bool isKept=false;
				bool isRefused=false;
				ComputerPref? computerPrefNow=null;
				ComputerPref computerPrefSent=computerPrefWanted.Copy();
				try {
					if(SetupListCalls.IsRouted()) {
						if(computerPrefStored.ComputerPrefNum==0) {
							ApiWorkstations.CreateSettings(computerPrefStored);
						}
						computerPrefSent.ComputerPrefNum=computerPrefStored.ComputerPrefNum;
						computerPrefSent.ComputerName=computerPrefStored.ComputerName;
						computerPrefNow=ApiWorkstations.UpdateSettings(computerPrefSent,computerPrefStored,isBackground:true,computerPrefWaited);
						computerPrefStored=computerPrefSent;//not computerPrefNow: a change waiting already holds the values from before it, and would undo another computer's
						if(computerPrefNow!=null) {
							_actionSaved?.Invoke(computerPrefSent,computerPrefNow.Copy());
						}
					}
				}
				catch(ApiException ex) {
					isKept=ex.Status==0 || ex.Status==401 || ex.Status==408 || ex.Status==429 || ex.Status>=500;//No answer, nobody signed in, or a server that is starting, too busy or in trouble: later. Else refused: dropped, and not sent again with the next change.
					if(!isKept) {
						isRefused=true;
						computerPrefSent.ComputerPrefNum=computerPrefStored.ComputerPrefNum;
						computerPrefStored=computerPrefSent;
					}
					ApiLog.Write("MA-ROUTE-1: this workstation's settings were not saved"+(isKept ? " yet" : "")+": "+ex.ToLogLine());
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					ApiLog.Write("MA-ROUTE-1: this workstation's settings were not saved: "+ex.GetType().Name);
				}
				lock(_lock) {
					_computerPrefStored=computerPrefStored;
					if(computerPrefNow!=null) {
						NoteFromElsewhere(computerPrefSent,computerPrefNow);
					}
					else if(isRefused) {
						_dictFromElsewhere.Clear();//what was refused is not sent again with the next change
					}
					_computerPrefWaited=isKept ? computerPrefWanted : null;
					if(isKept) {
						_isRunning=false;
						System.Threading.Monitor.PulseAll(_lock);
						return;
					}
					if(_computerPrefWanted==computerPrefWanted) {//nothing newer came meanwhile
						_computerPrefWanted=null;
					}
				}
			}
		}

		///<summary>Waits until nothing runs, at most limit: before the session ends. What is left then goes with the next sign-in.</summary>
		public void Finish(TimeSpan limit) {
			DateTime dateTimeEnd=DateTime.UtcNow+limit;
			lock(_lock) {
				while(_isRunning) {
					TimeSpan timeSpanLeft=dateTimeEnd-DateTime.UtcNow;
					if(timeSpanLeft<=TimeSpan.Zero) {
						return;
					}
					System.Threading.Monitor.Wait(_lock,timeSpanLeft);
				}
			}
		}

		///<summary>The key of this workstation's settings once they are stored, else 0.</summary>
		public long GetComputerPrefNum() {
			lock(_lock) {
				return _computerPrefStored?.ComputerPrefNum??0;
			}
		}
	}
}
