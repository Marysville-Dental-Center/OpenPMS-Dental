// The windows of ImageShares on the OpenPMS API: its answers made into what they show (ImageSharing.cs), and what they send.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental.ImageShares {
	///<summary>Every call runs in the background. funcSaved: the screen that is answered with a save, so that the list behind the window is new with it; null for none.</summary>
	public sealed class ApiImageSharing:IImageSharing {
		private readonly Func<IApiSavedScreen?> _funcSaved;
		private readonly object _lock=new object();
		///<summary>The presses that were sent, by their key: the same object is the same press (ImageShareCalls.Save).</summary>
		private readonly Dictionary<Guid,object> _dictionaryPresses=new Dictionary<Guid,object>();

		public ApiImageSharing(Func<IApiSavedScreen?>? funcSaved=null) {
			_funcSaved=funcSaved??(() => null);
		}

		#region Calls
		public Task<Comparison> LineUpAsync(long patNum,long docNumBefore,long docNumAfter,IReadOnlyList<MarkedPlace> listMarkedPlaces,CancellationToken cancellationToken) {
			return RunAsync(() => ToComparison(ImageShareCalls.LineUp(patNum,docNumBefore,docNumAfter,listMarkedPlaces.Select(x => (x.XBefore,x.YBefore,x.XAfter,x.YAfter)).ToList())),cancellationToken);
		}

		public Task<BeforeAfterData?> ReadAsync(long patNum,CancellationToken cancellationToken) {
			return RunAsync(() => ImageSharesShown.From(ImageShareCalls.ReadShares(patNum))?.Data,cancellationToken);
		}

		public Task<Image> GetPictureAsync(long docNum,CancellationToken cancellationToken) {
			return RunAsync(() => ToImage(ImageShareCalls.Draw(docNum,0,"Comparison",cancellationToken).bytes),cancellationToken);
		}

		///<summary>The whole earlier photo, only flipped as its record says: to lie over a camera's live picture.</summary>
		public static Task<Image> GetEarlierPictureAsync(long docNum,CancellationToken cancellationToken) {
			return RunAsync(() => ToImage(ImageShareCalls.Draw(docNum,0,"View",cancellationToken).bytes),cancellationToken);
		}

		public Task<(Image image,string sourceVersion)> GetForPatientAsync(ImageToShare imageToShare,CancellationToken cancellationToken) {
			return RunAsync(() => {
				(byte[] bytes,string eTag)=ImageShareCalls.Draw(imageToShare.DocNum,imageToShare.MountNum,"Patient",cancellationToken);
				return (ToImage(bytes),eTag);
			},cancellationToken);
		}

		public Task<SharesSaved> SaveAsync(long patNum,IReadOnlyList<ShareItem> listShareItems,bool isNotify,Guid idempotencyKey,CancellationToken cancellationToken) {
			object press;
			lock(_lock) {
				if(!_dictionaryPresses.TryGetValue(idempotencyKey,out press!)) {
					press=new object();
					_dictionaryPresses[idempotencyKey]=press;
				}
			}
			SaveImageSharesRequest saveImageSharesRequest=ToRequest(patNum,listShareItems,isNotify);
			IApiSavedScreen? apiSavedScreen=_funcSaved();
			//Not ended by the window's closing: a save that is on its way is done.
			return RunAsync(() => {
				using IDisposable? disposable=ApiSaveScope.For(apiSavedScreen);
				return ToSaved(ImageShareCalls.Save(press,saveImageSharesRequest));
			},CancellationToken.None);
		}

		///<summary>What fails is said in words for staff; an image that changed is told apart.</summary>
		private static async Task<T> RunAsync<T>(Func<T> funcWork,CancellationToken cancellationToken) {
			try {
				return await Task.Run(funcWork,cancellationToken).ConfigureAwait(false);
			}
			catch(ApiException ex) when(ex.Code==ImageShareCalls.CodeSourceChanged || ex.Status==412) {//412: the before and after itself is no longer the one that was read
				throw new SourceChangedException(ex.Message,ex);
			}
		}

		///<summary>Its own copy: a picture made from a stream needs the stream as long as it lives.</summary>
		private static Image ToImage(byte[] arrayBytes) {
			using MemoryStream memoryStream=new MemoryStream(arrayBytes);
			using Image image=Image.FromStream(memoryStream);
			return new Bitmap(image);
		}
		#endregion

		#region From the API
		///<summary>A word that this program does not know counts as the careful one: to look at.</summary>
		public static Comparison ToComparison(ImageComparison imageComparison) {
			bool isKnown=Enum.TryParse(imageComparison.State,out ComparisonState comparisonState) && Enum.IsDefined(typeof(ComparisonState),comparisonState);
			return new Comparison {
				ComparisonNum=imageComparison.ComparisonNum??0,Version=imageComparison.Version??"",State=isKnown ? comparisonState : ComparisonState.ToLookAt,SetNum=imageComparison.SetNum??0,
				Title=imageComparison.Title,View=imageComparison.View??"",Caption=imageComparison.Caption??"",ShowsDates=imageComparison.ShowsDates,StartAt=Math.Clamp(imageComparison.StartAt,0,100),
				AspectRatio=(double)imageComparison.AspectRatio,Before=ToSide(imageComparison.Before),After=ToSide(imageComparison.After),
				LinedUpBy=imageComparison.LinedUpBy=="Points" ? ComparisonLinedUpBy.Points : (imageComparison.LinedUpBy=="Server" ? ComparisonLinedUpBy.Server : ComparisonLinedUpBy.Person),
				IsSure=imageComparison.IsSure,Fit=ToFit(imageComparison.Fits),Doubt=ToDoubt(imageComparison.Reason),Proposed=ToProposed(imageComparison)
			};
		}

		private static Comparison? ToProposed(ImageComparison imageComparison) {
			if(imageComparison.Proposed==null) {
				return null;
			}
			ComparisonSide before=ToSide(imageComparison.Before);
			ComparisonSide after=ToSide(imageComparison.After);
			return new Comparison { AspectRatio=(double)imageComparison.Proposed.AspectRatio,Before=before.With(x => x.Frame=ToFrame(imageComparison.Proposed.Before)),After=after.With(x => x.Frame=ToFrame(imageComparison.Proposed.After)),
				IsSure=imageComparison.IsSure,Fit=ToFit(imageComparison.Fits),Doubt=ToDoubt(imageComparison.Reason) };
		}

		private static ComparisonSide ToSide(ImageComparisonSide imageComparisonSide) {
			return new ComparisonSide(imageComparisonSide.DocNum,imageComparisonSide.Label,imageComparisonSide.DateCreated==null ? (DateTime?)null : PracticeClock.FromApi(imageComparisonSide.DateCreated),
				new Size(Math.Max(1,imageComparisonSide.PixelWidth),Math.Max(1,imageComparisonSide.PixelHeight)),
				new ComparisonFrame((double)imageComparisonSide.X,(double)imageComparisonSide.Y,(double)imageComparisonSide.Width,(double)imageComparisonSide.Degrees,imageComparisonSide.IsFlipped)) { SourceVersion=imageComparisonSide.SourceVersion };
		}

		private static ComparisonFrame ToFrame(ImageComparisonFrame imageComparisonFrame) {
			return new ComparisonFrame((double)imageComparisonFrame.X,(double)imageComparisonFrame.Y,(double)imageComparisonFrame.Width,(double)imageComparisonFrame.Degrees,imageComparisonFrame.IsFlipped);
		}

		private static ComparisonFit ToFit(string? fits) {
			switch(fits) {
				case "All":
					return ComparisonFit.All;
				case "Upper":
					return ComparisonFit.Upper;
				case "Lower":
					return ComparisonFit.Lower;
				default:
					return ComparisonFit.None;
			}
		}

		private static ComparisonDoubt ToDoubt(string? reason) {
			switch(reason) {
				case "few_parts":
					return ComparisonDoubt.FewParts;
				case "two_ways":
					return ComparisonDoubt.TwoWays;
				case "little_in_common":
					return ComparisonDoubt.LittleInCommon;
				case "another_angle":
					return ComparisonDoubt.AnotherAngle;
				case "other_picture":
					return ComparisonDoubt.OtherPicture;
				case "one_jaw":
					return ComparisonDoubt.OneJaw;
				case "image_changed":
					return ComparisonDoubt.ImageChanged;
				default:
					return ComparisonDoubt.None;
			}
		}

		///<summary>funcGetName: the name of a member of the patient's family.</summary>
		public static SharedImage ToShared(ImageShare imageShare,Func<long,string> funcGetName) {
			return new SharedImage {
				ShareNum=imageShare.ShareNum,DocNum=imageShare.DocNum??0,MountNum=imageShare.MountNum??0,ComparisonNum=imageShare.ComparisonNum??0,Caption=imageShare.Caption??"",
				DateTimeShared=PracticeClock.FromApi(imageShare.DateTimeShared),SharedBy=Userods.GetName(imageShare.UserNumShared),HasChanged=imageShare.HasChanged==true,IsEnded=imageShare.DateTimeEnded!=null,
				Looks=imageShare.Looks,DateTimeLastLook=imageShare.DateTimeLastLook==null ? (DateTime?)null : PracticeClock.FromApi(imageShare.DateTimeLastLook),
				LookedBy=ShareTexts.Join((imageShare.LookedPatNums??new List<long>()).Select(funcGetName).Where(x => x!="").ToList())
			};
		}

		///<summary>Who sees what is shared with the patient. Each is in the family that came with the same answer; one who is not there has no name to show, and is left out of account rather than counted as nobody.</summary>
		public static List<PortalReader> ToReaders(IEnumerable<ImagesModulePortalReadersItem> enumerableReaders,Func<long,string> funcGetName) {
			return enumerableReaders.Select(x => new PortalReader(x.PatNum,funcGetName(x.PatNum)=="" ? "#"+x.PatNum.ToString(System.Globalization.CultureInfo.InvariantCulture) : funcGetName(x.PatNum),x.CanSignIn,
				x.NoticeBy=="Email" ? NoticeWay.Email : (x.NoticeBy=="Text" ? NoticeWay.Text : NoticeWay.None),x.NoticeBy!=null ? "" : ToNoNotice(x.NoNotice))).ToList();
		}

		private static string ToNoNotice(string? noNotice) {
			switch(noNotice) {
				case "JobOff":
					return Lans.g("ImageShares","the practice has not turned on this message (Workflow).");
				case "OptedOut":
					return Lans.g("ImageShares","they don't want such messages.");
				case "NoAddress":
					return Lans.g("ImageShares","there is no e-mail address, and no number that takes texts.");
				default:
					return "";
			}
		}

		private static SharesSaved ToSaved(ImageSharesSaved imageSharesSaved) {
			return new SharesSaved(imageSharesSaved.Shares.Select(x => ToShared(x,y => "")).ToList(),imageSharesSaved.Comparisons.Select(ToComparison).ToList());
		}
		#endregion

		#region To the API
		public static SaveImageSharesRequest ToRequest(long patNum,IReadOnlyList<ShareItem> listShareItems,bool isNotify) {
			return new SaveImageSharesRequest { PatNum=patNum,Notify=isNotify,Items=listShareItems.Select(ToItem).ToList() };
		}

		///<summary>Only what its Do takes: the API refuses any other member.</summary>
		private static ImageShareItem ToItem(ShareItem shareItem) {
			ImageShareItem imageShareItem=new ImageShareItem { Do=shareItem.Do.ToString() };
			imageShareItem.ShareNum=ToNum(shareItem.ShareNum);
			imageShareItem.DocNum=ToNum(shareItem.DocNum);
			imageShareItem.MountNum=ToNum(shareItem.MountNum);
			imageShareItem.ComparisonNum=ToNum(shareItem.ComparisonNum);
			imageShareItem.Comparison=shareItem.Comparison==null ? null : ToSave(shareItem.Comparison);
			imageShareItem.Version=ToText(shareItem.Version);
			imageShareItem.SourceVersion=ToText(shareItem.SourceVersion);
			imageShareItem.Caption=shareItem.Comparison==null ? shareItem.Caption : null;//those of a whole before and after stand in it
			return imageShareItem;
		}

		private static ImageComparisonSave ToSave(Comparison comparison) {
			return new ImageComparisonSave { ComparisonNum=ToNum(comparison.ComparisonNum),Version=ToText(comparison.Version),Title=ToText(comparison.Title),Caption=comparison.Caption,ShowsDates=comparison.ShowsDates,
				StartAt=(int)Math.Round(Math.Clamp(comparison.StartAt,0,100)),AspectRatio=ToPart(comparison.AspectRatio),Before=ToSideSave(comparison.Before),After=ToSideSave(comparison.After),LinedUpBy=comparison.LinedUpBy.ToString() };
		}

		private static ImageComparisonSideSave ToSideSave(ComparisonSide comparisonSide) {
			return new ImageComparisonSideSave { DocNum=comparisonSide.DocNum,SourceVersion=ToText(comparisonSide.SourceVersion),Label=ToText(comparisonSide.Label),Frame=new ImageComparisonFrame { X=ToPart(comparisonSide.Frame.X),Y=ToPart(comparisonSide.Frame.Y),
				Width=ToPart(comparisonSide.Frame.Width),Degrees=ToPart(comparisonSide.Frame.Degrees),IsFlipped=comparisonSide.Frame.IsFlipped } };
		}

		///<summary>A millionth of the picture is less than any pixel.</summary>
		private static decimal ToPart(double part) {
			return Math.Round((decimal)part,6);
		}

		private static long? ToNum(long num) {
			return num==0 ? (long?)null : num;
		}

		private static string? ToText(string text) {
			return text=="" ? null : text;
		}
		#endregion
	}
}
