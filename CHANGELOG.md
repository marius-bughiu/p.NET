# Changelog

## Unreleased

The compatibility check now compares the Windows release surface and the runtime members each accessor targets. The first baseline uses Windows x64 .NET 10.0.16 metadata. This records changes introduced by runtime servicing. The generator and the published 1.0.0 package are unchanged.

### Breaking differences from 1.0.0 on Windows

The following six 1.0.0 signatures resolve on 10.0.5 and have no exact match on 10.0.16. Code using them can fail at runtime after a patch update.

- `SocketAsyncEventArgs.p_sendPacketsFileHandles` loses its backing field.
- `TarEntry.p_ExtractRelativeToDirectory`, `p_ExtractRelativeToDirectoryAsync`, `p_ExtractToFileInternal` and `p_ExtractToFileInternalAsync` lose their original method signatures.
- `TarEntry.p_GetDestinationAndLinkPaths` returns a three-element tuple in the new build. The 1.0.0 return value has two elements.

Prefer the public tar extraction and socket APIs when possible. Keep private access behind a tested fallback if a deployment spans runtimes or operating systems.

The same package also includes Windows-specific targets. On macOS Arm64 10.0.16, 463 of its 9,986 signatures have no exact match, including private fields of `RegistryKey`. Test the package on the target OS even if a locally generated build succeeds.

### Differences on the historical runtime

Eight signatures generated on 10.0.16 have no exact 10.0.5 target. These include the new tuple return above, `SafeNCryptHandle.p_ownershipLock`, `FileSystemEnumerable<T>.p_expression`, `FileSystemEnumerator<T>.p_expression`, `FileSystemEnumerator<T>.p_isFirstGetData` and three `SocketAsyncEventArgs` members (`p_socketAddressBufferSize`, `p_CompleteSendPacketsOperation` and `p_FreeSendPacketsPins`). See the [complete signatures](compatibility/windows-10.0.5-missing.txt).
