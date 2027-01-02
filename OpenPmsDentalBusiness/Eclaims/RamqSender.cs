// LEGACY-SEND, slice LS-7 (docs/specs/canada-claims-program.md, C7): claims to RAMQ (Quebec) at a practice whose claims the OpenPMS API keeps. Nothing uploads them: the program makes a file, which staff
// upload by hand, and the claims stay waiting until somebody marks them sent. The API gives the numbers in the file and keeps them with its text, for the next ones are counted from there.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	public static class RamqSender {
		///<summary>Makes the file of these claims and shows with actionShow what staff do with it. Always false: no claim is sent.</summary>
		public static bool MakeFile(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> listClaimSendQueueItems,Action<string> actionShow,ClaimLaunchReport claimLaunchReport) {
			string refusal=ClaimsLegacySetting.GetCanadaSendRefusal(clearinghouseClin);
			if(refusal!="") {
				actionShow(refusal);
				return false;
			}
			if(!Directory.Exists(clearinghouseClin.ExportPath)) {
				actionShow(Ramq.GetTextNoFolder(clearinghouseClin));
				return false;
			}
			RamqBatch ramqBatch=new RamqBatch(clearinghouseClin,listClaimSendQueueItems);
			if(LegacySender.PrepareAndMake(clearinghouseClin,listClaimSendQueueItems,ramqBatch,actionShow,isAutomatic:false,claimLaunchReport,isWithFiles:false,out LegacySender? legacySender)) {
				legacySender!.RunForFile(ramqBatch,actionShow);
			}
			return false;
		}
	}

	///<summary>The one file of these claims, for LegacySender.RunForFile.</summary>
	public sealed class RamqBatch:ILegacyBatch {
		private readonly Clearinghouse _clearinghouseClin;
		private readonly List<ClaimSendQueueItem> _listClaimSendQueueItems;
		private Dictionary<long,int> _dictCounters=new Dictionary<long,int>();

		public RamqBatch(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> listClaimSendQueueItems) {
			_clearinghouseClin=clearinghouseClin;
			_listClaimSendQueueItems=listClaimSendQueueItems;
		}

		public void SignIn(Clearinghouse clearinghouseSignedIn) {
		}

		public void SetBegun(LegacyClaimSend legacyClaimSend,LegacySendNote legacySendNote) {
			_dictCounters=legacyClaimSend.Claims.Where(x => x.CarrierTransCounter!=null).ToDictionary(x => x.ClaimNum,x => x.CarrierTransCounter!.Value);
		}

		public string MakeFile(int batchNum,List<LegacyClaimFile>? listLegacyClaimFiles,ClaimLaunchReport claimLaunchReport,Action<string> actionMessage,out string error) {
			error="";
			if(_listClaimSendQueueItems.Exists(x => !_dictCounters.ContainsKey(x.ClaimNum))) {
				error=Lans.g("Canadian",CanadianClaimBatch.TextNoNumbers);
				return "";
			}
			return Ramq.MakeXml(_clearinghouseClin,_listClaimSendQueueItems,x => _dictCounters[x]);
		}

		///<summary>Not used: nothing is handed over.</summary>
		public ClaimLaunchResult HandOver(int batchNum,string messageText,ClaimLaunchReport claimLaunchReport,Action<string> actionMessage) {
			return ClaimLaunchResult.NotSent("");
		}

		///<summary>Whether a note is one of a file for RAMQ.</summary>
		public static bool IsOf(LegacySendEntry legacySendEntry) {
			return legacySendEntry.ListFiles.Count>0 && string.Equals(Path.GetExtension(legacySendEntry.ListFiles[^1].Path),".zip",StringComparison.OrdinalIgnoreCase);
		}

		///<summary>After a stop: with the file there, or a folder that cannot be looked into, its numbers are used.</summary>
		public static FinishLegacyClaimSendRequest MakeFinishAfterStop(LegacySendEntry legacySendEntry) {
			string path=legacySendEntry.ListFiles[^1].Path;
			bool isWritten=legacySendEntry.Step==LegacySendStep.Known ? legacySendEntry.HandedOver==nameof(ClaimHandedOver.FileWritten) : File.Exists(path) || !Directory.Exists(Path.GetDirectoryName(path));
			return new FinishLegacyClaimSendRequest { Result=LegacyFinish.StateNotSent,Reason=LegacyFinish.GetReason(Ramq.GetNote(isWritten ? Path.GetFileName(path) : "")),
				HandedOver=isWritten ? nameof(ClaimHandedOver.FileWritten) : null,MessageText=LegacyFinish.GetText(legacySendEntry.Message) };
		}

		///<summary>funcBeforeFile: told the file's path before it is written, and notes it; false: it is not written. The file's name; "" with error when it could not be saved.</summary>
		public string Save(string messageText,Func<string,bool> funcBeforeFile,out string error) {
			return Ramq.SaveFile(_clearinghouseClin,messageText,out error,funcBeforeFile);
		}
	}
}
