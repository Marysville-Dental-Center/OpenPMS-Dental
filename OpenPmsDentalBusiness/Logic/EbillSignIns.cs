// The sign-ins of the Electronic Billing window for the statement service, one for each row (the default and each clinic). They are in the OpenPMS API's key store and never shown back: the window
// knows whether a row has one, and sends what was typed or removed when it is saved.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	///<summary>A sign-in for the statement service as it goes with a save, when the service's address is changed.</summary>
	public sealed class EbillSignIn {
		public long EbillNum { get; }
		public string UserName { get; }
		public string Password { get; }

		public EbillSignIn(long ebillNum,string userName,string password) {
			EbillNum=ebillNum;
			UserName=userName;
			Password=password;
		}
	}

	public sealed class EbillSignIns {
		private readonly HashSet<long> _hashSetKept;
		///<summary>By the window's row; a blank name and password take the kept ones away.</summary>
		private readonly Dictionary<Ebill,(string userName,string password)> _dictToSend=new Dictionary<Ebill,(string userName,string password)>();

		///<summary>listEbillNumsKept: the rows whose sign-in the API has.</summary>
		public EbillSignIns(IEnumerable<long> listEbillNumsKept) {
			_hashSetKept=new HashSet<long>(listEbillNumsKept);
		}

		///<summary>What the two boxes had when the row was left. Blank boxes change nothing: not what is kept, and not that it is to be removed.</summary>
		public void SetTyped(Ebill ebill,string userName,string password) {
			if(userName!="" || password!="") {
				_dictToSend[ebill]=(userName,password);
			}
			else if(!IsRemoved(ebill)) {
				_dictToSend.Remove(ebill);
			}
		}

		public (string userName,string password) GetTyped(Ebill ebill) {
			return _dictToSend.TryGetValue(ebill,out (string userName,string password) signIn) ? signIn : ("","");
		}

		public bool IsKept(Ebill ebill) {
			return ebill.EbillNum!=0 && _hashSetKept.Contains(ebill.EbillNum);
		}

		public bool IsRemoved(Ebill ebill) {
			return _dictToSend.TryGetValue(ebill,out (string userName,string password) signIn) && signIn.userName=="" && signIn.password=="";
		}

		///<summary>The kept sign-in goes with the save, and what was typed is forgotten.</summary>
		public void Remove(Ebill ebill) {
			if(IsKept(ebill)) {
				_dictToSend[ebill]=("","");
			}
			else {
				_dictToSend.Remove(ebill);
			}
		}

		///<summary>The kept sign-ins that nobody typed or removed in this window: with another address of the service, each is typed again.</summary>
		public List<Ebill> GetNotTyped(IEnumerable<Ebill> enumerableEbills) {
			return enumerableEbills.Where(x => IsKept(x) && !_dictToSend.ContainsKey(x)).ToList();
		}

		///<summary>Those typed for rows that have one stored, for a save that changes the service's address.</summary>
		public List<EbillSignIn> GetTypedOfKept() {
			return _dictToSend.Where(x => IsKept(x.Key) && !IsRemoved(x.Key)).Select(x => new EbillSignIn(x.Key.EbillNum,x.Value.userName,x.Value.password)).ToList();
		}

		///<summary>After the rows are saved, so that a new one has its number. Throws ApiException; what was sent isn't sent again by the next try.</summary>
		public void Save() {
			foreach(KeyValuePair<Ebill,(string userName,string password)> pair in _dictToSend.ToList()) {
				ApiStatements.SetEbillCredentials(pair.Key.EbillNum,pair.Value.userName,pair.Value.password);
				if(IsRemoved(pair.Key)) {
					_hashSetKept.Remove(pair.Key.EbillNum);
				}
				else {
					_hashSetKept.Add(pair.Key.EbillNum);
				}
				_dictToSend.Remove(pair.Key);
			}
		}
	}
}
