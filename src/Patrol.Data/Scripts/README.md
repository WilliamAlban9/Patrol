# Scripts de base de datos

Cada cambio de esquema o de procedimiento es un script numerado que DbUp aplica una sola vez, en orden:

- `0001_CreateTables.sql`, `0002_...`: tablas (nombres en inglés, plural, PascalCase).
- Procedimientos almacenados: un script por procedimiento con `CREATE OR ALTER PROCEDURE` y prefijo `sp`.

Los scripts se incrustan en el ensamblado `Patrol.Data`. Nunca se cambia la base de datos a mano.
