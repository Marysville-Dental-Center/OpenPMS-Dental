// The whole pictures of the before and afters that are looked at, each fetched once for each version of its image.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDental.ImageShares {
	///<summary>Used on the window's thread alone. An image that was changed has another SourceVersion once the two are lined up anew, and is fetched again: so the picture that a person sees is never older than the version that a save gives back. Disposing it disposes the pictures: whoever draws them has let go of them before.</summary>
	public sealed class ComparisonPictures:IDisposable {
		private readonly IImageSharing _imageSharing;
		private readonly Dictionary<(long docNum,string sourceVersion),Image> _dictionaryImages=new Dictionary<(long docNum,string sourceVersion),Image>();
		private readonly HashSet<(long docNum,string sourceVersion)> _hashSetAsked=new HashSet<(long docNum,string sourceVersion)>();
		private readonly HashSet<(long docNum,string sourceVersion)> _hashSetFailed=new HashSet<(long docNum,string sourceVersion)>();
		private readonly CancellationTokenSource _cancellationTokenSource=new CancellationTokenSource();
		private bool _isDisposed;

		public ComparisonPictures(IImageSharing imageSharing) {
			_imageSharing=imageSharing;
		}

		///<summary>A picture came, or did not.</summary>
		public event EventHandler? Changed;
		///<summary>Why one did not come, for staff, or "".</summary>
		public string Failure { get; private set; }="";

		public Image? Get(ComparisonSide comparisonSide) {
			return _dictionaryImages.TryGetValue((comparisonSide.DocNum,comparisonSide.SourceVersion),out Image? image) ? image : null;
		}

		public bool HasBoth(Comparison comparison) {
			return Get(comparison.Before)!=null && Get(comparison.After)!=null;
		}

		public bool HasAll(IEnumerable<Comparison> enumerableComparisons) {
			return enumerableComparisons.All(HasBoth);
		}

		///<summary>Those that did not come may come now: a person did something, or the module has read anew.</summary>
		public void TryFailedAgain() {
			_hashSetAsked.ExceptWith(_hashSetFailed);
			_hashSetFailed.Clear();
			Failure="";
		}

		///<summary>Those of a before and after that were not asked for yet.</summary>
		public async void Ask(Comparison comparison) {
			foreach((long docNum,string sourceVersion) in new[] { (comparison.Before.DocNum,comparison.Before.SourceVersion),(comparison.After.DocNum,comparison.After.SourceVersion) }) {
				if(_isDisposed || !_hashSetAsked.Add((docNum,sourceVersion))) {
					continue;
				}
				try {
					Image image=await _imageSharing.GetPictureAsync(docNum,_cancellationTokenSource.Token);
					if(_isDisposed) {
						image.Dispose();
						return;
					}
					_dictionaryImages[(docNum,sourceVersion)]=image;
				}
				catch(OperationCanceledException) {
					return;//the window was closed
				}
				catch(Exception ex) {
					ShareLog.Write("The picture of a before and after was not shown",ex,docNum);
					if(_isDisposed) {
						return;
					}
					_hashSetFailed.Add((docNum,sourceVersion));
					Failure=ex.Message;
				}
				Changed?.Invoke(this,EventArgs.Empty);
			}
		}

		public void Dispose() {
			if(_isDisposed) {
				return;
			}
			_isDisposed=true;
			_cancellationTokenSource.Cancel();
			_cancellationTokenSource.Dispose();
			foreach(Image image in _dictionaryImages.Values) {
				image.Dispose();
			}
			_dictionaryImages.Clear();
		}
	}
}
