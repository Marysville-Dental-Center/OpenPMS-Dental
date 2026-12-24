// MA-ROUTE-PREFS (docs/port-notes/MA-ROUTE-PREFS.md): the identifier of the practice's domain (the preference DomainObjectGuid), found by a domain sign-in while none is stored.
// Whoever stores it decides which domain the practice trusts, so only a user with SecurityAdmin does; until then each computer uses what it found, in memory.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness {
	///<summary>The domain's identifier as sign-in uses it, stored or found. Never shows a message.</summary>
	public static class DomainGuid {
		private static readonly object _lock=new object();
		private static string _guidFound="";
		///<summary>The login path _guidFound was found at: with another path it is not used.</summary>
		private static string _pathFound="";
		private static bool _isKeptLogged;

		///<summary>The stored identifier; while it is blank, the one this computer found at the login path in this run of the program; else "".</summary>
		public static string Get() {
			Meth.NoCheckMiddleTierRole();
			string guidStored=PrefC.GetString(PrefName.DomainObjectGuid);
			return string.IsNullOrEmpty(guidStored) ? GetFound() : guidStored;
		}

		///<summary>For a sign-in, with the identifier the directory at the login path gave: returns the one to compare with, which is the stored one, or guidDirectory while
		///none is stored. That one is then used on this computer from now on, and stored once a user with SecurityAdmin is signed in (Save).</summary>
		public static string GetOrTake(string guidDirectory) {
			Meth.NoCheckMiddleTierRole();
			string guidStored=PrefC.GetString(PrefName.DomainObjectGuid);
			if(!string.IsNullOrEmpty(guidStored)) {
				return guidStored;
			}
			lock(_lock) {
				_guidFound=guidDirectory;
				_pathFound=PrefC.GetString(PrefName.DomainLoginPath);
			}
			if(Security.IsUserLoggedIn) {
				Save();
			}
			return guidDirectory;
		}

		///<summary>At each sign-in: stores the identifier found, if none is stored and the user signed in has SecurityAdmin. Else it stays for the next user who has; it is found
		///again at the next start. Never throws: a sign-in does not depend on it.</summary>
		public static void Save() {
			Meth.NoCheckMiddleTierRole();
			try {
				if(GetFound()=="" || Security.CurUser==null || !string.IsNullOrEmpty(PrefC.GetString(PrefName.DomainObjectGuid))) {
					return;
				}
				if(!Security.IsAuthorized(EnumPermType.SecurityAdmin,true)) {
					if(!_isKeptLogged) {
						_isKeptLogged=true;
						Api.ApiLog.Write("The domain's identifier (DomainObjectGuid) is not stored yet: the user signed in does not have SecurityAdmin. This computer uses it all the same.");
					}
					return;
				}
				if(!Api.PreferencesArea.PreferenceSave.KeepUntilSignIn(PrefName.DomainObjectGuid,GetFound())) {//through the API it is sent in the background, as this user
					Prefs.UpdateString(PrefName.DomainObjectGuid,GetFound());
				}
			}
			catch(Exception ex) {//a database message can quote values
				Api.ApiLog.Write("The domain's identifier (DomainObjectGuid) was not stored: "+ex.GetType().Name);
			}
		}

		private static string GetFound() {
			lock(_lock) {
				return _guidFound!="" && _pathFound==PrefC.GetString(PrefName.DomainLoginPath) ? _guidFound : "";
			}
		}

		///<summary>Tests only: a program that has just been started.</summary>
		public static void Forget() {
			lock(_lock) {
				_guidFound="";
				_pathFound="";
			}
			_isKeptLogged=false;
		}
	}
}
