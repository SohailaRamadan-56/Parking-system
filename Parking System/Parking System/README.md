# Parking System

A Windows Forms parking management application for CS312 (ADO.NET and Complete Database-Driven Application).
It manages vehicles, parking slots and tickets using SQL Server.

## Requirements

- Visual Studio 2022 with the .NET desktop development workload
- .NET 8 SDK
- SQL Server Express (instance name SQLEXPRESS) and SQL Server Management Studio (SSMS)

## Database setup

1. Open SSMS and connect to .\SQLEXPRESS.
2. Open ParkingDB_Setup.sql and click Execute.
   The script creates the ParkingDB database, all tables, keys, and sample data.
3. If your SQL Server instance has a different name, edit the connection string in
   Parking System/DatabaseHelper.cs.

## Running the project

1. Open Parking System.sln in Visual Studio.
2. Build the solution and press F5.

Login: username admin, password admin123

## Database design

- Vehicles (VehicleId PK, Plate UNIQUE, Owner, Phone, Type)
- Slots (SlotId PK, SlotNumber UNIQUE, Zone, Status)
- Tickets (TicketId PK, VehicleId FK, SlotId FK, EntryTime, ExitTime, Fee, Paid)
- Users (UserId PK, Username UNIQUE, PasswordHash)