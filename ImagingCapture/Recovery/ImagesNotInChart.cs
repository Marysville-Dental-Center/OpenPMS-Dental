// MA-ROUTE-IMAGES (docs/port-notes/MA-ROUTE-IMAGES.md, "An image that was taken is never lost"): the images on this computer that the server did not take, which are not in the patients' charts: what the program says
// of them when somebody signs out or in, and what the computer's heartbeat tells the server, so that others hear of them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using ImagingCapture.Photo;
using ImagingDeviceManager.Capture;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace ImagingCapture.Recovery {
	///<summary>One image that is on this computer alone.</summary>
	public sealed class ImageNotInChart {
		public string Path { get; }
		public long PatNum { get; }
		public DateTime DateTimeTaken { get; }
		///<summary>It is sent by itself while who took it is signed in here; else somebody has to file it.</summary>
		public bool IsWaiting { get; }
		public long UserNumTook { get; }

		public ImageNotInChart(string path,long patNum,DateTime dateTimeTaken,bool isWaiting,long userNumTook) {
			Path=path;
			PatNum=patNum;
			DateTimeTaken=dateTimeTaken;
			IsWaiting=isWaiting;
			UserNumTook=userNumTook;
		}

		///<summary>X-rays whose save the server did not take (an unassigned capture for another reason was told to whoever was there), and every unsaved photo. folderPhotos: null for the program's own.</summary>
		public static List<ImageNotInChart> List(ICaptureFileStore captureFileStore,string? folderPhotos=null) {
			return captureFileStore.ListQuarantine().Where(x => x.WasNotTaken).Select(x => new ImageNotInChart(x.ImagePath,x.PatNum,x.ReceivedAt,x.IsWaiting,x.TakenByUserNum))
				.Concat(PhotoQuarantine.List(folderPhotos).Select(x => new ImageNotInChart(x.PathImage,x.PatNum,x.DateTimeTaken,x.IsWaiting,x.TakenByUserNum))).ToList();
		}
	}

	///<summary>What somebody who signs out or in is told.</summary>
	public sealed class ImagesNotInChartText {
		///<summary>Of this user: saved by themselves while they are signed in here.</summary>
		private readonly int _countWaiting;
		private readonly int _countForStaff;

		public ImagesNotInChartText(IReadOnlyCollection<ImageNotInChart> listImages,long userNum) {
			_countWaiting=listImages.Count(x => x.IsWaiting && x.UserNumTook==userNum);
			_countForStaff=listImages.Count-_countWaiting;
		}

		///<summary>A question; "" when none of theirs waits.</summary>
		public string GetSignOut() {
			if(_countWaiting==0) {
				return "";
			}
			return (_countWaiting==1 ? Lans.g("ImagesNotInChart","1 image that you took on this computer is not in the patient's chart yet, because the server could not be reached. It is saved by itself only while you are signed in here.")
				: _countWaiting+" "+Lans.g("ImagesNotInChart","images that you took on this computer are not in the patients' charts yet, because the server could not be reached. They are saved by themselves only while you are signed in here."))
				+"\r\n\r\n"+Lans.g("ImagesNotInChart","Leave now anyway?");
		}

		///<summary>"" when there are none.</summary>
		public string GetSignIn() {
			int count=_countWaiting+_countForStaff;
			if(count==0) {
				return "";
			}
			string text=count==1 ? Lans.g("ImagesNotInChart","1 image that was taken on this computer is not in the patient's chart.")
				: count+" "+Lans.g("ImagesNotInChart","images that were taken on this computer are not in the patients' charts.");
			if(_countWaiting>0) {
				text+="\r\n\r\n"+Lans.g("ImagesNotInChart","Saved by themselves as soon as the server answers, while you stay signed in here:")+" "+_countWaiting;
			}
			if(_countForStaff>0) {
				text+="\r\n\r\n"+Lans.g("ImagesNotInChart","To be filed by hand, from Unassigned captures (Setup, Imaging, Devices), or Camera, Unsaved photos:")+" "+_countForStaff;
			}
			return text;
		}
	}

	///<summary>What the heartbeat says (recordComputerHeartbeat, ImagesNotTaken). On a remote desktop several programs share this computer's folders, and each knows only its own user. So an image that waits counts only when it
	///waited at the last heartbeat too: who took it, signed in in any of them, would have sent it since (WaitingCaptures, every 30 seconds). All of them then say the same.</summary>
	public sealed class ImagesNotTakenCounter {
		private const int MAX_PATNUMS=100;
		private readonly object _lock=new object();
		private HashSet<string> _hashSetWaitingBefore=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		private HashSet<string> _hashSetWaitingNow=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		private bool _isNoneNow;
		///<summary>The server knows that there are none. Not at the start: the program may have stopped before it said so.</summary>
		private bool _isNoneTold;

		///<summary>As the server's capabilities said when somebody was signed in last. While nobody is, they are not known.</summary>
		public bool IsServed { get; set; }

		///<summary>The member for this heartbeat: Count, PatNums (the first 100) and Oldest. Count 0 says once that there are none any more; then null, which says nothing.</summary>
		public JsonObject? Make(IReadOnlyCollection<ImageNotInChart> listImages) {
			List<ImageNotInChart> listCounted;
			lock(_lock) {
				_hashSetWaitingNow=listImages.Where(x => x.IsWaiting).Select(x => x.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
				listCounted=listImages.Where(x => !x.IsWaiting || _hashSetWaitingBefore.Contains(x.Path)).ToList();
				_isNoneNow=listCounted.Count==0;
				if(_isNoneNow && _isNoneTold) {
					return null;
				}
			}
			return new JsonObject { ["Count"]=listCounted.Count,["PatNums"]=new JsonArray(listCounted.Select(x => x.PatNum).Where(x => x>0).Distinct().OrderBy(x => x).Take(MAX_PATNUMS).Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()),
				["Oldest"]=listCounted.Count==0 ? null : ToText(listCounted.Min(x => x.DateTimeTaken)) };
		}

		///<summary>Never opens a session and never throws: the heartbeat goes out while nobody is signed in too, when the practice's time zone is not known. Then it is this computer's, whose clock
		///the image has its time from.</summary>
		private static string? ToText(DateTime dateTime) {
			return PracticeClock.ToApiOrByThisComputer(dateTime)?.ToString(PracticeClock.FORMAT,CultureInfo.InvariantCulture);
		}

		///<summary>The heartbeat was answered: the server is there, and what waits is being sent. While it was away nothing is counted for having waited.</summary>
		public void Answered() {
			lock(_lock) {
				_hashSetWaitingBefore=_hashSetWaitingNow;
				_isNoneTold=IsServed && _isNoneNow;
			}
		}
	}
}
