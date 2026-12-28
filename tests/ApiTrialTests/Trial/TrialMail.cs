// The stand-in for a mail server that a trial's service and the program send to and read from: where it is, who it takes mail for, and where it puts what it took
// (docs/specs/api-trial.md, 4.13). It is on this computer, and nothing goes on from there.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;

namespace ApiTrialTests {
	///<summary>All names that the settings file and the stand-in have for mail are here and nowhere else.</summary>
	public sealed class TrialMail {
		///<summary>The only server that outside-connections.sql lets through.</summary>
		public const string HOST="127.0.0.1";
		///<summary>The stand-in decides by the recipient: whoever begins with "taken" gets the message, at "doubt" the connection ends after the whole text and before the answer, anybody else is
		///refused with 550.</summary>
		public const string TAKEN="taken@example.com";
		public const string TAKEN_TOO="taken2@example.com";
		public const string REFUSED="refused@example.com";
		public const string IN_DOUBT="doubt@example.com";
		///<summary>What the program's own way sent.</summary>
		public string FolderDirect { get; }
		///<summary>What the OpenPMS API sent. The same folder where both sides are the program (ScratchPair).</summary>
		public string FolderRouted { get; }

		public TrialMail(string folderDirect,string folderRouted) {
			FolderDirect=folderDirect;
			FolderRouted=folderRouted;
		}

		///<summary>From the settings file; null for a kit without the stand-in. funcGet gives "" for a line that is not there.</summary>
		public static TrialMail? Read(Func<string,string> funcGet) {
			string host=funcGet("TrialMail");
			if(host=="") {
				return null;
			}
			if(host!=HOST) {
				throw new TrialRefusedException("The stand-in for mail is on this computer only: TrialMail is not "+HOST+".");
			}
			foreach((string name,string address) in new[] { ("MailTaken",TAKEN),("MailRefused",REFUSED),("MailInDoubt",IN_DOUBT) }) {
				if(funcGet(name)!=address) {
					throw new TrialRefusedException("The actions send to "+address+", and "+name+" is another address.");
				}
			}
			TrialMail trialMail=new TrialMail(funcGet("MailFolderDirect"),funcGet("MailFolder"));
			if(trialMail.FolderDirect=="" || trialMail.FolderRouted=="") {
				throw new TrialRefusedException("TrialMail is set, but MailFolder or MailFolderDirect is not.");
			}
			if(string.Equals(Path.GetFullPath(trialMail.FolderDirect),Path.GetFullPath(trialMail.FolderRouted),StringComparison.OrdinalIgnoreCase)) {
				throw new TrialRefusedException("MailFolder and MailFolderDirect are the same folder: nobody could tell who sent a message.");
			}
			return trialMail;
		}
	}
}
