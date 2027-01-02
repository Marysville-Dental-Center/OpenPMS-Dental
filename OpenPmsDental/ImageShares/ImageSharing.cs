// What the windows Before and After and Share with Patient know and send (docs/specs/share-images.md). The names are those of the OpenPMS API: getImagesModule (its parts Shares and Comparison), getDocumentFile
// and getMountThumbnail (Drawn), saveImageShares.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDental.ImageShares {
	public enum ComparisonState {
		///<summary>The server made it and is sure of it.</summary>
		Ready,
		///<summary>The server made it and is not sure: its best try.</summary>
		ToLookAt,
		///<summary>A person made or changed it.</summary>
		Made
	}

	public enum ComparisonLinedUpBy {
		Server,
		///<summary>The server, from the places that a person marked.</summary>
		Points,
		Person
	}

	///<summary>Where the two lie right on each other.</summary>
	public enum ComparisonFit {
		///<summary>Nowhere for sure.</summary>
		None,
		All,
		///<summary>The mouth was open differently: only the upper teeth.</summary>
		Upper,
		Lower
	}

	///<summary>Why one is to be looked at.</summary>
	public enum ComparisonDoubt {
		None,
		FewParts,
		TwoWays,
		LittleInCommon,
		AnotherAngle,
		OtherPicture,
		///<summary>The mouth was open differently: only the upper or the lower teeth fit, and the records don't say that they are those that were treated.</summary>
		OneJaw,
		///<summary>One of the two was cropped, turned or flipped after a person had worked on it or it was shared: the frame lies elsewhere now.</summary>
		ImageChanged
	}

	public sealed class ComparisonSide:ShareValue<ComparisonSide> {
		public long DocNum { get; set; }
		public string Label { get; set; }
		public DateTime? DateCreated { get; set; }
		public Size SizePicture { get; set; }
		public ComparisonFrame Frame { get; set; }
		///<summary>Of the image as it was when the API answered this, whether its frame still fits or not (Doubt says that). It goes back with a save, which the server refuses when the image was cropped, turned, flipped or replaced since.</summary>
		public string SourceVersion { get; set; }="";

		public ComparisonSide(long docNum,string label,DateTime? dateCreated,Size sizePicture,ComparisonFrame frame) {
			DocNum=docNum;
			Label=label;
			DateCreated=dateCreated;
			SizePicture=sizePicture;
			Frame=frame;
		}
	}

	///<summary>Two images of a patient, lined up. Immutable: every change makes another one.</summary>
	public sealed class Comparison:ShareValue<Comparison> {
		///<summary>0 for one that is not kept yet.</summary>
		public long ComparisonNum { get; set; }
		public string Version { get; set; }="";
		public ComparisonState State { get; set; }
		///<summary>The same for the views that belong together; 0 for one alone.</summary>
		public long SetNum { get; set; }
		public string Title { get; set; }="";
		///<summary>"Front", "Right side": for staff, to choose among the views of a set; "" when nothing says it.</summary>
		public string View { get; set; }="";
		public string Caption { get; set; }="";
		public bool ShowsDates { get; set; }=true;
		public double StartAt { get; set; }=50;
		public double AspectRatio { get; set; }=4/3d;
		public ComparisonSide Before { get; set; }=null!;
		public ComparisonSide After { get; set; }=null!;
		public ComparisonLinedUpBy LinedUpBy { get; set; }
		public bool IsSure { get; set; }
		public ComparisonFit Fit { get; set; }
		public ComparisonDoubt Doubt { get; set; }
		///<summary>Nobody is sure of it: it goes out only by itself, by who looked at it.</summary>
		public bool IsToLookAt => State==ComparisonState.ToLookAt || Doubt==ComparisonDoubt.ImageChanged;
		///<summary>What the server proposed, of one that a person has changed; else null. Only its frames and its shape count.</summary>
		public Comparison? Proposed { get; set; }

		public ComparisonSide GetSide(BeforeAfterSide side) {
			return side==BeforeAfterSide.Before ? Before : After;
		}

		public Comparison WithFrame(BeforeAfterSide side,ComparisonFrame frame) {
			ComparisonSide comparisonSide=GetSide(side).With(x => x.Frame=frame);
			return side==BeforeAfterSide.Before ? With(x => x.Before=comparisonSide) : With(x => x.After=comparisonSide);
		}
	}

	public enum NoticeWay {
		///<summary>They can't be told; NoNotice says why.</summary>
		None,
		Email,
		Text
	}

	///<summary>Somebody who sees in the patient portal what is shared with the patient. NoNotice: why they can't be told, in the words for staff.</summary>
	public sealed class PortalReader:ShareValue<PortalReader> {
		public long PatNum { get; set; }
		public string Name { get; set; }
		public bool CanSignIn { get; set; }
		public NoticeWay NoticeWay { get; set; }
		public string NoNotice { get; set; }

		public PortalReader(long patNum,string name,bool canSignIn,NoticeWay noticeWay,string noNotice="") {
			PatNum=patNum;
			Name=name;
			CanSignIn=canSignIn;
			NoticeWay=noticeWay;
			NoNotice=noNotice;
		}
	}

	///<summary>What is shared with a patient, now or earlier. One of DocNum, MountNum and ComparisonNum is not 0.</summary>
	public sealed class SharedImage:ShareValue<SharedImage> {
		public long ShareNum { get; set; }
		public long DocNum { get; set; }
		public long MountNum { get; set; }
		public long ComparisonNum { get; set; }
		public string Caption { get; set; }="";
		public DateTime DateTimeShared { get; set; }
		public string SharedBy { get; set; }="";
		///<summary>The patient sees an earlier picture than the image shows now.</summary>
		public bool HasChanged { get; set; }
		public bool IsEnded { get; set; }
		public int Looks { get; set; }
		public DateTime? DateTimeLastLook { get; set; }
		public string LookedBy { get; set; }="";
	}

	public sealed class SharePatient:ShareValue<SharePatient> {
		public long PatNum { get; set; }
		public string Name { get; set; }
		public int? Age { get; set; }

		public SharePatient(long patNum,string name,int? age) {
			PatNum=patNum;
			Name=name;
			Age=age;
		}
	}

	///<summary>What this user may: the program's own look at the rights, so that a button can say which one is missing. The server checks each again.</summary>
	public sealed class ShareRights:ShareValue<ShareRights> {
		public bool CanShare { get; set; }
		public bool CanStop { get; set; }
		public bool CanMake { get; set; }

		public ShareRights(bool canShare,bool canStop,bool canMake) {
			CanShare=canShare;
			CanStop=canStop;
			CanMake=canMake;
		}
	}

	///<summary>What the window Before and After opens with: the views of one set, or one alone, the one to show first.</summary>
	public sealed class BeforeAfterData:ShareValue<BeforeAfterData> {
		public SharePatient Patient { get; set; }
		public IReadOnlyList<PortalReader> Readers { get; set; }
		public IReadOnlyList<Comparison> Comparisons { get; set; }
		public IReadOnlyList<SharedImage> Shares { get; set; }

		public BeforeAfterData(SharePatient patient,IReadOnlyList<PortalReader> readers,IReadOnlyList<Comparison> comparisons,IReadOnlyList<SharedImage> shares) {
			Patient=patient;
			Readers=readers;
			Comparisons=comparisons;
			Shares=shares;
		}
	}

	///<summary>An image or mount to share. One of DocNum and MountNum is not 0.</summary>
	public sealed class ImageToShare:ShareValue<ImageToShare> {
		public long DocNum { get; set; }
		public long MountNum { get; set; }
		public string Description { get; set; }
		///<summary>Arrows or texts lie on it, which the patient does not see.</summary>
		public bool HasDrawings { get; set; }

		public ImageToShare(long docNum,long mountNum,string description) {
			DocNum=docNum;
			MountNum=mountNum;
			Description=description;
		}
	}

	///<summary>As ImageShareDo of the specification.</summary>
	public enum ShareDo {
		Share,
		Redraw,
		ChangeCaption,
		Stop,
		SaveComparison,
		DeleteComparison,
		PutAway
	}

	public sealed class ShareItem:ShareValue<ShareItem> {
		public ShareDo Do { get; set; }
		public long ShareNum { get; set; }
		public long DocNum { get; set; }
		public long MountNum { get; set; }
		public long ComparisonNum { get; set; }
		///<summary>One that is not kept yet or was changed: it is saved with the same step.</summary>
		public Comparison? Comparison { get; set; }
		public string Version { get; set; }="";
		public string? Caption { get; set; }
		///<summary>Of the picture that the person has seen: the save refuses when the image has changed since.</summary>
		public string SourceVersion { get; set; }="";

		public ShareItem(ShareDo shareDo) {
			Do=shareDo;
		}
	}

	public sealed class SharesSaved:ShareValue<SharesSaved> {
		public IReadOnlyList<SharedImage> Shares { get; set; }
		public IReadOnlyList<Comparison> Comparisons { get; set; }

		public SharesSaved(IReadOnlyList<SharedImage> shares,IReadOnlyList<Comparison> comparisons) {
			Shares=shares;
			Comparisons=comparisons;
		}
	}

	///<summary>The image has changed since its picture was fetched: show it again and let the person decide again.</summary>
	public sealed class SourceChangedException:Exception {
		public SourceChangedException(string message,Exception? exceptionInner=null):base(message,exceptionInner) { }
	}

	///<summary>The OpenPMS API, as the two windows use it. Each call may come back on any thread, and ends with an exception whose text can be shown.</summary>
	public interface IImageSharing {
		///<summary>What two images would make, lined up by the server, or anew by the places that a person marked in both. Nothing is kept by it.</summary>
		Task<Comparison> LineUpAsync(long patNum,long docNumBefore,long docNumAfter,IReadOnlyList<MarkedPlace> listMarkedPlaces,CancellationToken cancellationToken);

		///<summary>What there is of the patient now; null when the server has nothing to say.</summary>
		Task<BeforeAfterData?> ReadAsync(long patNum,CancellationToken cancellationToken);

		///<summary>One side of a before and after, whole. The caller disposes it.</summary>
		Task<Image> GetPictureAsync(long docNum,CancellationToken cancellationToken);

		///<summary>An image or mount as the patient will get it, and its version. The caller disposes the picture.</summary>
		Task<(Image image,string sourceVersion)> GetForPatientAsync(ImageToShare imageToShare,CancellationToken cancellationToken);

		///<summary>All or none. idempotencyKey: the same for a second try of the same press.</summary>
		Task<SharesSaved> SaveAsync(long patNum,IReadOnlyList<ShareItem> listShareItems,bool isNotify,Guid idempotencyKey,CancellationToken cancellationToken);
	}

	///<summary>The same place in both pictures, in parts of the whole picture's width and height.</summary>
	public sealed class MarkedPlace:ShareValue<MarkedPlace> {
		public double XBefore { get; set; }
		public double YBefore { get; set; }
		public double XAfter { get; set; }
		public double YAfter { get; set; }

		public MarkedPlace(double xBefore,double yBefore,double xAfter,double yAfter) {
			XBefore=xBefore;
			YBefore=yBefore;
			XAfter=xAfter;
			YAfter=yAfter;
		}
	}
}
