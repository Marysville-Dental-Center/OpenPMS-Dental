// Change User of a signature box, through the OpenPMS API (docs/specs/api-procedures.md, 7.1, "Signatures"): the other person signs in on this computer's client for
// the window that is open, their session makes that box's signature and nothing else, and it ends when the window closes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;

namespace OpenPmsDentalBusiness.Api {
	///<summary>Where the user who signs was changed: logSignerChange's Place, by name.</summary>
	public enum ApiSignerPlace {
		ProcedureNote,
		GroupNote,
		GroupNoteSignature2,
		OrthoChart,
	}

	///<summary>A person who signs instead of the signed-in user. Their token leaves this class only on a call, by Put.</summary>
	public sealed class ApiSigner {
		///<summary>How many people Openpms-Signer takes, for an operation that takes several.</summary>
		public const int MAX_SEVERAL=10;
		public const string CodeSignerSession="signer_session";
		private readonly ApiSession _apiSession;
		public long UserNum => _apiSession.UserNum;

		internal ApiSigner(ApiSession apiSession) {
			_apiSession=apiSession;
		}

		///<summary>Puts on the call who signs, each null for the signed-in user. Throws ApiException when that person's session has ended: they sign in again with Change
		///User.</summary>
		public static void Put(ApiCall apiCall,ApiSigner? apiSigner,ApiSigner? apiSigner2=null) {
			apiCall.TokenSigner=apiSigner?.GetToken(apiCall.Operation);
			apiCall.TokenSigner2=apiSigner2?.GetToken(apiCall.Operation);
		}

		///<summary>The same for an operation that takes several persons (x-signer: many): first who signs now.</summary>
		public static void PutSeveral(ApiCall apiCall,IReadOnlyList<ApiSigner> listSigners) {
			Put(apiCall,listSigners.FirstOrDefault());
			apiCall.ArrayTokensSignerMore=listSigners.Skip(1).Select(x => x.GetToken(apiCall.Operation)).ToArray();
		}

		private string GetToken(ApiOperation apiOperation) {
			try {
				return _apiSession.GetAccessToken();
			}
			catch(ApiException ex) when(ApiSession.IsEndedException(ex)) {
				throw new ApiException(apiOperation.OperationId,403,CodeSignerSession,"",
					Lans.g(nameof(ApiSigners),"The sign-in of the user who signs has ended. Click Change User and sign in again."),null,ex);
			}
		}
	}

	///<summary>The people who signed in with Change User in one window, by signature box (1, or 2 for a group note's second). Dispose, when the window closes, signs all
	///of them out. The signed-in user signs in a box without one.</summary>
	public sealed class ApiSigners:IDisposable {
		private readonly object _lock=new object();
		private List<ApiSession> _listSessions=new List<ApiSession>();
		private readonly Dictionary<int,ApiSigner> _dictSigners=new Dictionary<int,ApiSigner>();
		///<summary>Everyone who signed in, each once with the last sign-in, by box; the last one last.</summary>
		private readonly List<(int box,ApiSigner apiSigner)> _listEveryone=new List<(int box,ApiSigner apiSigner)>();
		///<summary>Changes in the window of a procedure that is not stored yet: logged once it has its number.</summary>
		private readonly List<(ApiSignerPlace place,long patNum,long userNumFrom,ApiSigner apiSigner)> _listNotLogged
			=new List<(ApiSignerPlace,long,long,ApiSigner)>();

		///<summary>Who signs in this box, null for the signed-in user.</summary>
		public ApiSigner? Get(int box=1) {
			lock(_lock) {
				return _dictSigners.TryGetValue(box,out ApiSigner? apiSigner) ? apiSigner : null;
			}
		}

		///<summary>Everyone who signed in this box while the window is open, also those who do not sign now: first who signs now, when that is not the signed-in user.</summary>
		public List<ApiSigner> GetAll(int box=1) {
			lock(_lock) {
				_dictSigners.TryGetValue(box,out ApiSigner? apiSignerNow);
				return _listEveryone.Where(x => x.box==box).Select(x => x.apiSigner).Reverse().OrderByDescending(x => x==apiSignerNow).ToList();
			}
		}

		///<summary>The user the program let sign in (its own password, or the domain's) signs in this box from now on. Throws ApiException when the API does not take
		///them: the box keeps who it had.</summary>
		public void Change(int box,long userNum,bool isDomainAuthenticated) {
			Change(box,userNum,isDomainAuthenticated,null,0,0,0);
		}

		///<summary>As the other one, and with place the API writes the program's log entry, which there is only after a domain sign-in. procNum: 0 or less for a
		///procedure not stored yet (LogWaiting).</summary>
		public void Change(int box,long userNum,bool isDomainAuthenticated,ApiSignerPlace? place,long patNum,long procNum,long userNumFrom) {
			ApiSession apiSession=GetSession();
			ApiSigner apiSigner;
			if(userNum==apiSession.UserNum) {
				apiSigner=new ApiSigner(apiSession);
			}
			else {
				ApiSession apiSessionSigner=ApiSession.Open(apiSession.Transport,TimeProvider.System,userNum,
					isDomainAuthenticated ? ApiAuthMethod.Directory : ApiAuthMethod.Password,ODEnvironment.MachineName,logComputerName:Security.GetComplexComputerName());
				lock(_lock) {
					_listSessions.Add(apiSessionSigner);
				}
				apiSigner=new ApiSigner(apiSessionSigner);
			}
			if(place!=null && isDomainAuthenticated) {
				if(procNum>0 || place==ApiSignerPlace.OrthoChart) {//the orthodontic chart has no procedure
					Log(place.Value,patNum,procNum,userNumFrom,apiSigner);
				}
				else {
					lock(_lock) {
						_listNotLogged.Add((place.Value,patNum,userNumFrom,apiSigner));
					}
				}
			}
			lock(_lock) {
				if(userNum==apiSession.UserNum) {
					_dictSigners.Remove(box);
				}
				else {
					_dictSigners[box]=apiSigner;
					_listEveryone.RemoveAll(x => x.box==box && x.apiSigner.UserNum==userNum);
					_listEveryone.Add((box,apiSigner));
				}
			}
		}

		///<summary>The procedure or group note of the window is stored now: logs who changed before. A failure is only noted: what the window saved is saved.</summary>
		public void LogWaiting(long procNum) {
			List<(ApiSignerPlace place,long patNum,long userNumFrom,ApiSigner apiSigner)> listNotLogged;
			lock(_lock) {
				listNotLogged=new List<(ApiSignerPlace,long,long,ApiSigner)>(_listNotLogged);
				_listNotLogged.Clear();
			}
			foreach((ApiSignerPlace place,long patNum,long userNumFrom,ApiSigner apiSigner) in listNotLogged) {
				try {
					Log(place,patNum,procNum,userNumFrom,apiSigner);
				}
				catch(ApiException ex) {
					ApiLog.Write("A change of who signs was not entered in the security log: "+ex.ToLogLine());
				}
			}
		}

		private static void Log(ApiSignerPlace place,long patNum,long procNum,long userNumFrom,ApiSigner apiSigner) {
			ApiCall apiCall=new ApiCall(ApiOperations.LogSignerChange) {
				Body=new LogSignerChangeRequest { Place=place.ToString(),PatNum=patNum,ProcNum=procNum>0 ? procNum : (long?)null,FromUserNum=userNumFrom } };
			ApiSigner.Put(apiCall,apiSigner);
			GetSession().Send<ApiEmpty>(apiCall);
		}

		private static ApiSession GetSession() {
			return (Rows.ApiRows.FuncGetSessionOverride??ApiConnection.GetSession)();
		}

		///<summary>These people, to be signed out by whoever takes them: a call that is still running when the window closes, or that is made after it. What is not logged yet goes
		///along.</summary>
		public ApiSigners HandOver() {
			ApiSigners apiSigners=new ApiSigners();
			lock(_lock) {
				foreach(KeyValuePair<int,ApiSigner> keyValuePair in _dictSigners) {
					apiSigners._dictSigners[keyValuePair.Key]=keyValuePair.Value;
				}
				_dictSigners.Clear();
				apiSigners._listEveryone.AddRange(_listEveryone);
				_listEveryone.Clear();
				apiSigners._listNotLogged.AddRange(_listNotLogged);
				_listNotLogged.Clear();
				apiSigners._listSessions=_listSessions;
				_listSessions=new List<ApiSession>();
			}
			return apiSigners;
		}

		///<summary>Signs everyone out. Never throws; a second one does nothing.</summary>
		public void Dispose() {
			List<ApiSession> listSessions;
			lock(_lock) {
				listSessions=_listSessions;
				_listSessions=new List<ApiSession>();
				_dictSigners.Clear();
				_listEveryone.Clear();
				_listNotLogged.Clear();
			}
			foreach(ApiSession apiSession in listSessions) {
				apiSession.SignOut();
			}
		}
	}
}
