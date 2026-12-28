// Runs the actions of one area on the routed side alone, and has every save sent by somebody who may not do it first (docs/specs/api-trial.md, 4.11).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using MySqlConnector;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests {
	public sealed class RefusalRun:IDisposable {
		///<summary>Of the start (tools/ApiTrial/practice.sql): the one clinic of trial.oneclinic, and another one.</summary>
		public const string CLINIC_OF_USER="6000001";
		private const string CLINIC_OTHER="6000002";
		///<summary>Each pass ends with a kind of request that was done; an action has fewer kinds than this.</summary>
		private const int MAX_PASSES=40;
		private readonly ITrialPair _trialPair;
		private readonly Actions.ActionList _actionList;
		private readonly string _user;
		private readonly Dictionary<string,List<(string Kind,long Key)>> _dictKinds;
		///<summary>The kinds of requests that were done and changed something. Tried once more they would only end the tries of the other actions.</summary>
		private readonly HashSet<string> _hashSetKindsDone=new HashSet<string>(StringComparer.Ordinal);
		private SideProcess? _sideProcess;
		public RefusalResult Result { get; }
		public DateTime Limit { get; set; }=DateTime.MaxValue;
		///<summary>Tried after the actions, those of the area.</summary>
		public IReadOnlyList<RefusalByHand> ByHand { get; set; }=Array.Empty<RefusalByHand>();
		///<summary>As TrialRun.Words.</summary>
		public string Words { get; set; }="";

		public RefusalRun(ITrialPair trialPair,string area,string user,KnownFaults knownFaults) {
			if(!trialPair.IsRouted || (user!=TrialUser.AllButNamed && user!=TrialUser.NoPermission && user!=TrialUser.OneClinic)) {
				throw new ArgumentException("Refusals are tried through the API, as "+TrialUser.AllButNamed+", "+TrialUser.NoPermission+" or "+TrialUser.OneClinic+".");
			}
			_trialPair=trialPair;
			_user=user;
			_actionList=Actions.ActionLists.Get(area);
			Actions.ActionLists.CheckMail(area,trialPair);
			Result=new RefusalResult(area,user,knownFaults,GetPermission) { OperationsWriting=Enum.TryParse(area,out ApiArea apiArea) ? ApiRouting.GetOperationIds(apiArea).Where(x => RequestRecorder.FindOperation(x)?.Method!="GET").ToList()
				: new List<string>() };
			using(DatabaseWatcher databaseWatcher=new DatabaseWatcher(trialPair.AddressB)) {
				_dictKinds=_actionList.Actions.Select(x => x.KindsOf).Where(x => x!="").Distinct().ToDictionary(x => x,x => databaseWatcher.ReadKinds(x));
			}
			Start();
			Result.NotRunBecause=_sideProcess!.Call(SideHost.NOT_SERVED,area);
		}

		private static string GetPermission(string operationId) {
			return RequestRecorder.FindOperation(operationId)?.Permission??"";
		}

		public void Dispose() {
			_sideProcess?.Dispose();
			_trialPair.Reset(Array.Empty<string>());
		}

		private void Start() {
			TrialGuard.CheckPair(_trialPair.AddressA,_trialPair.AddressB);
			MoveToOtherClinic(isStart:true);
			_sideProcess=new SideProcess(_trialPair.AddressB,string.Join(",",_actionList.AreasRouted));
		}

		private void Reset() {
			_sideProcess?.Dispose();
			_sideProcess=null;
			_trialPair.Reset(Array.Empty<string>());
			Start();
		}

		///<summary>For the user of one clinic: every patient, and what belongs to one, is another clinic's. The operatories only before the side's process has read them.</summary>
		private void MoveToOtherClinic(bool isStart=false) {
			if(_user!=TrialUser.OneClinic) {
				return;
			}
			using MySqlConnection mySqlConnection=_trialPair.AddressB.Open();
			List<string> listTables=new List<string>();
			using(MySqlCommand mySqlCommand=new MySqlCommand("SELECT TABLE_NAME FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=@name AND COLUMN_NAME IN ('ClinicNum','PatNum') "
				+"AND TABLE_NAME NOT LIKE 'openpms\\_trial\\_%' GROUP BY TABLE_NAME HAVING COUNT(*)=2"+(isStart ? " OR (TABLE_NAME IN ('claimpayment','operatory') AND MAX(COLUMN_NAME)='ClinicNum')" : ""),mySqlConnection))
			{
				mySqlCommand.Parameters.AddWithValue("@name",_trialPair.AddressB.Name);
				using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
				while(mySqlDataReader.Read()) {
					listTables.Add(mySqlDataReader.GetString(0));
				}
			}
			foreach(string table in listTables) {
				using MySqlCommand mySqlCommand=new MySqlCommand("UPDATE `"+table+"` SET ClinicNum=@other WHERE ClinicNum<>@other",mySqlConnection);
				mySqlCommand.Parameters.AddWithValue("@other",long.Parse(CLINIC_OTHER,CultureInfo.InvariantCulture));
				mySqlCommand.ExecuteNonQuery();
			}
		}

		///<summary>The result is written after each action: a run that was stopped can be read too.</summary>
		public void RunArea() {
			foreach(TrialAction trialAction in _actionList.Actions.Where(x => TrialRun.IsAskedFor(x.Name,Words))) {
				if(DateTime.Now>Limit) {
					Result.Problems.Add("not run, the time for the area was over: "+trialAction.Name);
					continue;
				}
				(string kind,long key)=("",0);
				if(trialAction.KindsOf!="") {//what somebody may do does not depend on how old the row is
					List<(string Kind,long Key)> listKinds=_dictKinds[trialAction.KindsOf].Where(x => !trialAction.RowsLeftOut.ContainsKey(x.Key)).ToList();
					if(listKinds.Count==0) {
						continue;
					}
					(kind,key)=listKinds[0];
				}
				Result.CountActions++;
				Run(trialAction,kind,key);
				Result.Write();
			}
			foreach(RefusalByHand refusalByHand in ByHand.Where(x => x.Area==Result.Area && TrialRun.IsAskedFor(x.Name,Words))) {
				TryWithoutAction(refusalByHand.Name,SideHost.SEND_BY_HAND,JsonSerializer.Serialize(refusalByHand));
			}
			if(Words=="") {
				RunOperationsNotTried();
			}
		}

		///<summary>The area's operations that no action sends: one request each, on the rows that the actions have left. What needs more than its types say is in the result as unclear.</summary>
		private void RunOperationsNotTried() {
			foreach(string operationId in Result.GetOperationsNotTried()) {
				if(DateTime.Now>Limit) {
					Result.Problems.Add("not run, the time for the area was over: "+operationId);
					continue;
				}
				TryWithoutAction(RefusalResult.NO_ACTION,SideHost.SEND_REFUSED,operationId,_user);
			}
		}

		private void TryWithoutAction(string name,string command,params string[] arrayArgs) {
			try {
				_sideProcess!.Call(SideHost.SIGN_IN,TrialUser.Administrator);
				RefusalAnswer refusalAnswer=JsonSerializer.Deserialize<RefusalAnswer>(_sideProcess.Call(command,arrayArgs))!;
				refusalAnswer.Tries.ForEach(x => Result.Add(name,x));
				if(command==SideHost.SEND_BY_HAND || refusalAnswer.Tries.Any(x => x.Changes.Count>0)) {
					Reset();
				}
			}
			catch(Exception ex) when((ex is TimeoutException || ex is InvalidOperationException) && !ex.Message.Contains(nameof(TrialRefusedException))) {
				Result.Problems.Add((name==RefusalResult.NO_ACTION ? arrayArgs[0]+", which no action sends" : name)+": "+ex.GetType().Name+": "+ex.Message.Split('\n')[0].Trim());
				Reset();
			}
			Result.Write();
		}

		private void Run(TrialAction trialAction,string kind,long key) {
			for(int i=0;i<MAX_PASSES;i++) {
				RefusalAnswer refusalAnswer;
				try {
					refusalAnswer=RunOnce(trialAction,kind,key);
				}
				catch(Exception ex) when((ex is TimeoutException || ex is InvalidOperationException) && !ex.Message.Contains(nameof(TrialRefusedException))) {
					Result.Problems.Add(trialAction.Name+": "+ex.GetType().Name+": "+ex.Message.Split('\n')[0].Trim());
					Reset();
					return;
				}
				refusalAnswer.Tries.ForEach(x => Result.Add(trialAction.Name,x));
				if(!refusalAnswer.Act.IsDone) {
					Result.Problems.Add(trialAction.Name+": "+trialAction.User+" may not do it: the action needs another user.");
					return;
				}
				List<RefusalTry> listDone=refusalAnswer.Tries.Where(x => x.Changes.Count>0).ToList();
				if(listDone.Count==0) {
					return;
				}
				listDone.ForEach(x => _hashSetKindsDone.Add(x.Kind));
				Reset();//what it changed must not make the next request look wrong
			}
			Result.Problems.Add(trialAction.Name+": after "+MAX_PASSES+" passes there was still another request that was done.");
		}

		private RefusalAnswer RunOnce(TrialAction trialAction,string kind,long key) {
			_sideProcess!.Call(SideHost.SIGN_IN,trialAction.User);
			_sideProcess.Call(SideHost.ARRANGE,Result.Area,trialAction.Name,kind,key.ToString(CultureInfo.InvariantCulture));
			MoveToOtherClinic();
			if(trialAction.Read!=null) {
				_sideProcess.Call(SideHost.READ,Result.Area,trialAction.Name);
			}
			if(trialAction.Between!=null) {
				_sideProcess.Call(SideHost.BETWEEN,Result.Area,trialAction.Name);
			}
			return JsonSerializer.Deserialize<RefusalAnswer>(_sideProcess.Call(SideHost.ACT_REFUSED,Result.Area,trialAction.Name,_user,JsonSerializer.Serialize(_hashSetKindsDone)))!;
		}
	}
}
