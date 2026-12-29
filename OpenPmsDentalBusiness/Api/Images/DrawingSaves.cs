// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 3.6 and 4.7): what a person draws on an image, saved through the OpenPMS API as they draw: the screen shows it at once, and
// the saves go out behind it, one after the other in the order they were made. One that gets no answer holds those after it, until the user says to try again or to give
// them up; none is lost without a word.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	public static class DrawingSaves {
		private sealed class DrawingSave {
			///<summary>The drawing's number as the display has it: its own, or a temporary one below 0.</summary>
			public long ImageDrawNum;
			public Action Action=() => { };
			///<summary>READS-IMAGES: the open screens that show the drawing (ApiSaveScope), which ask for it again once it is saved.</summary>
			public IReadOnlyList<IApiSavedScreen> ListScreens=Array.Empty<IApiSavedScreen>();
		}

		private static readonly object _lock=new object();
		private static readonly List<DrawingSave> _listWaiting=new List<DrawingSave>();
		///<summary>The numbers of drawings whose temporary number the display may still use.</summary>
		private static readonly Dictionary<long,long> _dictNumbers=new Dictionary<long,long>();
		private static long _numTemporary;
		private static bool _isRunning;
		private static ApiException? _apiExceptionHeld;
		private static readonly List<ApiException> _listRefused=new List<ApiException>();

		///<summary>Asks the user about a save that failed: the exception, and whether it can be tried again. True to try again.</summary>
		private static Func<ApiException,bool,bool>? _funcAskTryAgain;
		///<summary>The windows' thread: the only one that asks.</summary>
		private static int _threadIdWindows;
		///<summary>A save failed: whoever shows the drawings calls Settle on its own thread, and reads them again when it says so.</summary>
		public static event EventHandler? Failed;
		///<summary>Something that was drawn is not stored yet: what the API answers now may be without it.</summary>
		public static bool IsWaiting {
			get {
				lock(_lock) {
					return _listWaiting.Count>0;
				}
			}
		}
		///<summary>Tests only: runs the saves at once instead of behind the screen.</summary>
		public static bool IsImmediate { get; set; }

		///<summary>Whoever shows the drawings calls it on the windows' thread, and with null when it goes away: what failed is then given up, with a line in the log.</summary>
		public static void SetAsker(Func<ApiException,bool,bool>? funcAskTryAgain) {
			_threadIdWindows=Environment.CurrentManagedThreadId;
			_funcAskTryAgain=funcAskTryAgain;
		}

		#region From the display
		///<summary>Saves a new drawing. It has a temporary number until it is stored.</summary>
		public static void Insert(ImageDraw imageDraw) {
			CheckPersons(imageDraw);
			lock(_lock) {
				imageDraw.ImageDrawNum=--_numTemporary;
			}
			long numTemporary=imageDraw.ImageDrawNum;
			ImageDraw imageDrawSent=imageDraw.Copy();//as it is now; the same object for each try, so that it is not made twice
			imageDrawSent.ImageDrawNum=0;
			Add(numTemporary,() => {
				long imageDrawNum=ApiRows.Insert(imageDrawSent);
				lock(_lock) {
					_dictNumbers[numTemporary]=imageDrawNum;
				}
				if(imageDraw.ImageDrawNum==numTemporary) {
					imageDraw.ImageDrawNum=imageDrawNum;
				}
			});
		}

		///<summary>Saves the drawing as it is now; the last of two who change it wins, as always. Also a finding of an analysis service: its points, colour and place can be changed by hand.</summary>
		public static void Update(ImageDraw imageDraw) {
			ImageDraw imageDrawSent=imageDraw.Copy();
			Add(imageDraw.ImageDrawNum,() => {
				imageDrawSent.ImageDrawNum=GetNumber(imageDrawSent.ImageDrawNum);
				ApiRows.Update(imageDrawSent);
			});
		}

		public static void Delete(long imageDrawNum) {
			Add(imageDrawNum,() => {
				try {
					ApiRows.Delete(new ImageDraw { ImageDrawNum=GetNumber(imageDrawNum) });
				}
				catch(ApiException ex) when(ex.Status==404) {
					ApiLog.Write("MA-ROUTE-IMAGES: a drawing was gone already: "+ex.ToLogLine());
				}
			});
		}

		///<summary>An analysis service's findings are added whole, and only with their image.</summary>
		private static void CheckPersons(ImageDraw imageDraw) {
			if(imageDraw.ImageAnnotVendor!=EnumImageAnnotVendor.OpenDental) {
				ImagesCalls.CheckDirect("ImageDraws, for a finding of an analysis service,");
			}
		}

		private static long GetNumber(long imageDrawNum) {
			lock(_lock) {
				return _dictNumbers.TryGetValue(imageDrawNum,out long number) ? number : imageDrawNum;
			}
		}
		#endregion From the display

		#region The saves, one after the other
		private static void Add(long imageDrawNum,Action action) {
			lock(_lock) {
				_listWaiting.Add(new DrawingSave { ImageDrawNum=imageDrawNum,Action=action,ListScreens=ApiSaveScope.GetScreens() });
			}
			Start();
		}

		private static void Start() {
			lock(_lock) {
				if(_isRunning || _apiExceptionHeld!=null || _listWaiting.Count==0) {
					return;
				}
				_isRunning=true;
			}
			if(IsImmediate) {
				Run();
				return;
			}
			_=System.Threading.Tasks.Task.Run(Run);
		}

		private static void Run() {
			bool isFailed=false;
			while(true) {
				DrawingSave drawingSave;
				lock(_lock) {
					if(_listWaiting.Count==0 || _apiExceptionHeld!=null) {
						_isRunning=false;
						Monitor.PulseAll(_lock);
						break;
					}
					drawingSave=_listWaiting[0];
				}
				ApiException? apiException=null;
				try {
					ApiSaveScope.RunFor(drawingSave.ListScreens,drawingSave.Action);
				}
				catch(ApiException ex) {
					apiException=ex;
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {//a fault of the program: said as a refusal, not lost on this thread
					apiException=ImagesCalls.MakeRefused(ApiOperations.UpdateImageDraw,0,"drawing_not_saved",ex.Message,ex);
				}
				lock(_lock) {
					if(apiException==null) {
						_listWaiting.Remove(drawingSave);
						continue;
					}
					isFailed=true;
					if(ImagesCalls.IsWithoutAnswer(apiException) && apiException.Code!="drawing_not_saved") {
						_apiExceptionHeld=apiException;
						continue;
					}
					_listRefused.Add(apiException);
					long number=GetNumber(drawingSave.ImageDrawNum);
					_listWaiting.RemoveAll(x => x==drawingSave || GetNumber(x.ImageDrawNum)==number);//what was done to the same drawing since has no use without it
				}
			}
			if(isFailed) {
				Failed?.Invoke(null,EventArgs.Empty);
			}
		}

		///<summary>Waits for the saves under way, and asks about what failed. Call it on the thread of the windows: when a save failed, and before the drawings are read again or
		///the image is left. True when something was not saved: the drawings on the screen are then not those that are stored. On another thread it only waits, and what failed
		///stays for the windows to ask about.</summary>
		public static bool Settle() {
			bool isGivenUp=false;
			bool isAsking=_funcAskTryAgain==null || _threadIdWindows==Environment.CurrentManagedThreadId;
			while(true) {
				ApiException? apiExceptionHeld;
				List<ApiException> listRefused;
				lock(_lock) {
					while(_isRunning) {
						Monitor.Wait(_lock);
					}
					if(!isAsking) {
						return false;
					}
					apiExceptionHeld=_apiExceptionHeld;
					listRefused=_listRefused.ToList();
					_listRefused.Clear();
				}
				foreach(ApiException apiException in listRefused) {
					isGivenUp=true;
					_funcAskTryAgain?.Invoke(apiException,false);
				}
				if(apiExceptionHeld==null) {
					return isGivenUp;
				}
				bool isAgain=_funcAskTryAgain!=null && _funcAskTryAgain(apiExceptionHeld,true);
				lock(_lock) {
					_apiExceptionHeld=null;
					if(!isAgain) {
						isGivenUp=true;
						ApiLog.Write("MA-ROUTE-IMAGES: "+_listWaiting.Count+" saves of drawings were given up.");
						_listWaiting.Clear();
					}
				}
				Start();
			}
		}
		#endregion The saves, one after the other
	}
}
