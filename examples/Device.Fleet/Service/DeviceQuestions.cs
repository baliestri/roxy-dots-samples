// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using DeviceFleet.Fleet;

namespace DeviceFleet.Service;

/// <summary>Questions about one device, which the loop answers at the next tick.</summary>
public sealed class DeviceQuestions(int capacity = 1024) {
  private readonly Channel<Question> _questions = Channel.CreateBounded<Question>(
    new BoundedChannelOptions(capacity) { SingleReader = false });

  /// <summary>
  ///   Returns false when too many questions wait, or after <see cref="Close" />. The answer is null for an unknown device,
  ///   and is canceled if the loop ends first.
  /// </summary>
  public bool TryAsk(uint device, [NotNullWhen(true)] out Task<DeviceState?>? answer) {
    // The request must not continue on the thread of the loop.
    var source = new TaskCompletionSource<DeviceState?>(TaskCreationOptions.RunContinuationsAsynchronously);
    answer = _questions.Writer.TryWrite(new Question(device, source)) ? source.Task : null;
    return answer is not null;
  }

  /// <summary>Answers the questions that were waiting when it was called.</summary>
  public void Answer(IDeviceFleet fleet) {
    for (var waiting = _questions.Reader.Count; waiting > 0 && _questions.Reader.TryRead(out var question); waiting--)
      question.Source.TrySetResult(fleet.TryGet(question.Device, out var state) ? state : null);
  }

  /// <summary>Cancels what is waiting, and refuses new questions.</summary>
  public void Close() {
    _questions.Writer.TryComplete();
    while (_questions.Reader.TryRead(out var question)) question.Source.TrySetCanceled();
  }

  [StructLayout(LayoutKind.Auto)]
  private readonly record struct Question(uint Device, TaskCompletionSource<DeviceState?> Source);
}
