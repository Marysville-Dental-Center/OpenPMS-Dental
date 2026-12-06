// Runs an engine's work on a thread-pool thread and hands its segments to the caller through a channel, so a caller on the UI thread awaits and is
// never blocked, even by an engine that blocks its own thread (whisper.cpp's whisper_full does). Package SCRIBE-0 (docs/specs/scribing.md,
// section 8.1).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness.Speech {
	//OpenPmsDentalBusiness has a Task class (the task list); here Task is the TPL's.
	using Task=System.Threading.Tasks.Task;

	public static class SpeechPump {
		///<summary>Starts produce on a thread-pool thread with a function that hands over one segment and a token that is cancelled when the caller
		///cancels, stops reading or the sequence fails, and yields the segments as they come. The sequence ends when produce returns; it ends with
		///produce's exception when produce throws, and with OperationCanceledException when the caller cancels. Leaving the sequence early cancels
		///produce and waits for it to finish, so the engine's state is never freed under it.</summary>
		public static async IAsyncEnumerable<SpeechSegment> RunAsync(Func<Action<SpeechSegment>,CancellationToken,Task> funcProduce,
			[EnumeratorCancellation] CancellationToken cancellationToken=default)
		{
			Channel<SpeechSegment> channel=Channel.CreateUnbounded<SpeechSegment>(new UnboundedChannelOptions { SingleReader=true,SingleWriter=true });
			using(CancellationTokenSource cancellationTokenSource=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)) {
				CancellationToken cancellationTokenProduce=cancellationTokenSource.Token;
				Task taskProducer=Task.Run(async () => {
					try {
						await funcProduce(speechSegment => channel.Writer.TryWrite(speechSegment),cancellationTokenProduce).ConfigureAwait(false);
						cancellationTokenProduce.ThrowIfCancellationRequested();
						channel.Writer.TryComplete();
					}
					catch(Exception ex) {
						//Handed to the reader, which throws it; the task keeps it too.
						channel.Writer.TryComplete(ex);
						throw;
					}
				});
				try {
					await foreach(SpeechSegment speechSegment in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false)) {
						yield return speechSegment;
					}
				}
				finally {
					cancellationTokenSource.Cancel();
					//Wait for the engine to stop without throwing here: the reader has already thrown what the producer threw.
					await Task.WhenAny(taskProducer).ConfigureAwait(false);
					_=taskProducer.Exception;
				}
			}
		}
	}
}
