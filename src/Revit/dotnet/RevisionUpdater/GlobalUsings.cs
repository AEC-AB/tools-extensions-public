// Global using directives - these are available throughout the entire project

// .NET Core Framework namespaces
global using System;
global using System.Linq;
global using System.ComponentModel;
global using System.Threading;
global using System.Threading.Tasks;
global using System.Collections.Generic;

// Assistant Extension Framework - Type alias
global using Result = CW.Assistant.Extensions.Contracts.Result;

// Assistant Extension Framework namespaces
global using CW.Assistant.Extensions.Contracts;
global using CW.Assistant.Extensions.Contracts.Enums;
global using CW.Assistant.Extensions.Contracts.Attributes;
global using CW.Assistant.Extensions.Contracts.Collectors;

// Revit-specific extension framework namespaces
global using CW.Assistant.Extensions.Revit;
global using CW.Assistant.Extensions.Revit.Attributes;
global using CW.Assistant.Extensions.Revit.Collectors;

// Autodesk Revit API namespaces
global using Autodesk.Revit.DB;
global using Autodesk.Revit.UI;

// RevisionUpdater-specific namespaces
global using RevisionUpdater.Exceptions;
global using RevisionUpdater.Extensions;
global using RevisionUpdater.Handlers;
global using RevisionUpdater.Updaters;

// MVVM Framework namespaces
global using MVVMFluent;
global using MVVMFluent.WPF;

// RevisionUpdater Logging namespace
global using RevisionUpdater.Logging;