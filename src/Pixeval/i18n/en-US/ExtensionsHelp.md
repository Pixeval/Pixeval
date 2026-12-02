### Compatibility

Extension versions are strongly tied to the Pixeval application version. Pixeval cannot load incompatible extensions. Please ensure both versions match.

### Priority

Pixeval extensions have a priority that can be adjusted on the extension management page — the higher an extension is in the list, the higher its priority.

Some operations, such as translation, can use only one extension at a time. When the interface offers no way to choose an extension, Pixeval automatically uses the one with the highest priority.

### Uninstallation

Although Pixeval offers an uninstall option, [.NET limitations](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/libraries) prevent .NET extensions from unloading completely while the program is running. Therefore, after closing Pixeval, you need to manually go to the extensions folder and delete the specified extension.
