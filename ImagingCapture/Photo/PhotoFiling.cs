// The camera session's photos on their way into the chart (docs/specs/share-images.md, section 7): behind the screen, one after the other, so that the camera never waits for the server.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Threading.Tasks;
using CodeBase;

namespace ImagingCapture.Photo {
	///<summary>One photo that was taken: what goes into the chart, and what came of it.</summary>
	public sealed class PhotoToFile {
		///<summary>PhotoFiling's from Add on, which disposes it.</summary>
		public Bitmap Bitmap { get; set; }=null!;
		public PhotoShotPlan Plan { get; set; }=null!;
		public long PatNum { get; set; }
		public long CategoryDefNum { get; set; }
		///<summary>As it lies on this computer until it is in the chart. PathImage is "" when it could not be written yet.</summary>
		public PhotoUnsaved PhotoUnsaved { get; set; }=null!;
		///<summary>Stands for the document in the session until there is one; below 0.</summary>
		public long DocNumUntilFiled { get; set; }
		///<summary>Set when Filed is raised.</summary>
		public PhotoSaveResult Result { get; set; }=new PhotoSaveResult();
		///<summary>Of one that is not in the chart: whether it lies on this computer.</summary>
		public bool IsKept { get; set; }
		///<summary>Why it is not even there.</summary>
		public string ErrorKeeping { get; set; }="";
	}

	///<summary>Files photos in the order in which they were taken. It goes on after the session has ended, and a photo whose turn did not come before the program stopped is filed as any other that waits on
	///this computer: by its CaptureKey, so once.</summary>
	public sealed class PhotoFiling {
		///<summary>So long nothing else files a photo that is on its way here. After a stop of the program it is filed by itself when this is over; should it run out before, the two meet by the key.</summary>
		public static readonly TimeSpan TimeHeld=TimeSpan.FromMinutes(2);
		private readonly IPhotoStore _photoStore;
		private readonly Func<Bitmap,PhotoUnsaved,(string? path,string error)> _funcWrite;
		private Task _taskLast=Task.CompletedTask;

		///<summary>funcWrite: writes the photo and its sidecar on this computer.</summary>
		public PhotoFiling(IPhotoStore photoStore,Func<Bitmap,PhotoUnsaved,(string? path,string error)> funcWrite) {
			_photoStore=photoStore;
			_funcWrite=funcWrite;
		}

		///<summary>Of each photo, in order, on the thread that gave it: it is in the chart, or kept on this computer.</summary>
		public event EventHandler<PhotoToFile>? Filed;

		///<summary>How many are on their way.</summary>
		public int Count { get; private set; }

		///<summary>Comes back at once. The photo lies on this computer before, so that it is never lost.</summary>
		public void Add(PhotoToFile photoToFile) {
			PhotoUnsaved photoUnsaved=photoToFile.PhotoUnsaved;
			photoUnsaved.DateTimeHeldUntil=DateTime.Now+TimeHeld;
			if(photoUnsaved.PathImage=="") {
				Write(photoToFile);
			}
			else {
				PhotoQuarantine.Rewrite(photoUnsaved);
			}
			Count++;
			_taskLast=FileAsync(_taskLast,photoToFile);
		}

		private bool Write(PhotoToFile photoToFile) {
			(string? path,string error)=_funcWrite(photoToFile.Bitmap,photoToFile.PhotoUnsaved);
			photoToFile.PhotoUnsaved.PathImage=path??"";
			photoToFile.ErrorKeeping=error;
			return path!=null;
		}

		///<summary>Without ConfigureAwait(false): Count and Filed belong to the thread that gave the photo.</summary>
		private async Task FileAsync(Task taskBefore,PhotoToFile photoToFile) {
			await taskBefore;//never fails
			Task task=Task.Run(() => File(photoToFile));
			await Task.Yield();//never within Add, however fast it was: who gave the photo has not noted it yet
			await task;
			Count--;
			try {
				Filed?.Invoke(this,photoToFile);
			}
			catch(Exception ex) {//the next one goes on
				Logger.WriteLine("What came of a photo was not shown: "+ex.GetType().Name,"Imaging");
			}
		}

		///<summary>Everything that has to happen also when the window is gone. Never throws.</summary>
		private void File(PhotoToFile photoToFile) {
			PhotoUnsaved photoUnsaved=photoToFile.PhotoUnsaved;
			try {
				if(photoUnsaved.PathImage!="") {
					photoUnsaved.DateTimeHeldUntil=DateTime.Now+TimeHeld;//its turn may have come late
					PhotoQuarantine.Rewrite(photoUnsaved);
				}
				photoToFile.Result=PhotoSaver.Save(_photoStore,photoToFile.Bitmap,photoToFile.Plan,photoToFile.PatNum,photoToFile.CategoryDefNum);
			}
			catch(Exception ex) {
				photoToFile.Result=new PhotoSaveResult { Error="The photo could not be saved: "+ex.Message };
			}
			try {
				if(photoToFile.Result.Document!=null) {
					if(photoUnsaved.PathImage!="") {
						PhotoQuarantine.Discard(photoUnsaved);
					}
					return;
				}
				photoUnsaved.DateTimeHeldUntil=DateTime.MinValue;
				photoUnsaved.IsWaiting=photoToFile.Result.IsWaiting;
				photoUnsaved.Reason=photoToFile.Result.Error;
				photoToFile.IsKept=photoUnsaved.PathImage!="" ? PhotoQuarantine.Rewrite(photoUnsaved) : Write(photoToFile);
			}
			finally {
				photoToFile.Bitmap.Dispose();
			}
		}
	}
}
