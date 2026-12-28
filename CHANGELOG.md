# Changelog

## Unreleased

The compatibility check now compares the Windows release surface and the runtime members each accessor targets. The first baseline uses Windows x64 .NET 10.0.16 metadata. This records changes introduced by runtime servicing. The published 1.0.0 package is unchanged.

### Index formatting

In 1.0.0, `Index.FromEnd(3).p_ToStringFromEnd()` throws `BadImageFormatException`. It now returns `^3` and no longer triggers the PNET0001 warning added in source builds. Only the private method accessor takes the receiver by `ref`. The public extension still takes `Index` by value, so existing callers can use the updated DLL without recompiling.

### Compiler warning for four failing field wrappers

Recompiling calls to `TimeSpan.p_ticks`, `Index.p_value`, `KeyValuePair<TKey,TValue>.p_key` or `.p_value` now produces [PNET0001](README.md#pnet0001-unreleased). Builds that treat warnings as errors can fail. The warning flags the existing struct binding failure. The field signatures and runtime behavior are unchanged.

### Generic collection binding

The generator now keeps receiver type parameters on a private accessor type, as required by the [runtime's generic binding rules](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.compilerservices.unsafeaccessorattribute?view=net-10.0#remarks). This fixes `MissingFieldException` for `LinkedListNode<T>.p_item` and `List<T>.p_items` and `MissingMethodException` for `Collection<T>.p_SetItem` without changing the public wrappers. The compatibility report continues to include these targets. Execution tests cover both value and reference elements.

### Breaking differences from 1.0.0 on Windows

The following six 1.0.0 signatures resolve on 10.0.5 and have no exact match on 10.0.16. Code using them can fail at runtime after a patch update.

- `SocketAsyncEventArgs.p_sendPacketsFileHandles` loses its backing field.
- `TarEntry.p_ExtractRelativeToDirectory`, `p_ExtractRelativeToDirectoryAsync`, `p_ExtractToFileInternal` and `p_ExtractToFileInternalAsync` lose their original method signatures.
- `TarEntry.p_GetDestinationAndLinkPaths` returns a three-element tuple in the new build. The 1.0.0 return value has two elements.

Prefer the public tar extraction and socket APIs when possible. Keep private access behind a tested fallback if a deployment spans runtimes or operating systems.

The same package also includes Windows-specific targets. On macOS Arm64 10.0.16, 463 of its 9,986 signatures have no exact match, including private fields of `RegistryKey`. Test the package on the target OS even if a locally generated build succeeds.

### Differences on the historical runtime

Eight signatures generated on 10.0.16 have no exact 10.0.5 target. These include the new tuple return above, `SafeNCryptHandle.p_ownershipLock`, `FileSystemEnumerable<T>.p_expression`, `FileSystemEnumerator<T>.p_expression`, `FileSystemEnumerator<T>.p_isFirstGetData` and three `SocketAsyncEventArgs` members (`p_socketAddressBufferSize`, `p_CompleteSendPacketsOperation` and `p_FreeSendPacketsPins`). See the [complete signatures](compatibility/windows-10.0.5-missing.txt).
