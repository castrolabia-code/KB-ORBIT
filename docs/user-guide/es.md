# KB - ORBIT — Guía de usuario

*Tu universo. Tu espacio de trabajo.* · Castro Labs

## Instalación
1. Ejecuta `KB-ORBIT-<versión>-win-x64-setup.exe`. No pide permisos de administrador: se instala solo para tu usuario.
2. Si aparece **«Windows protegió su PC»**, es porque la compilación aún no está firmada digitalmente.
   Comprueba el hash SHA-256 (ver `docs/security/smartscreen.md`) y elige **Más información → Ejecutar de todas formas**.
3. **Versión portable**: descomprime el ZIP en cualquier carpeta y ejecuta `KB-ORBIT.exe`. Los datos se guardan en `OrbitData\`.

## Primer inicio
El asistente te deja elegir idioma, tema, modo de rendimiento, sonidos, posición de pestañas y dock, y opcionalmente
crear paneles a partir de tu escritorio actual. **Nunca se mueven tus archivos**: ORBIT solo guarda referencias.

## Conceptos
- **Espacios (ORBIT Spaces)**: pestañas como Inicio, Trabajo o Estudio musical. Cada una tiene sus paneles y puede
  tener su propio tema, fondo, dock y rendimiento. Clic derecho en una pestaña para gestionarla.
- **Paneles**: grupos de accesos. Arrastra archivos o carpetas desde el Explorador. Arrastra el panel por su cabecera
  (se alinea magnéticamente; mantén **Alt** para moverlo libremente) y cambia su tamaño desde la esquina.
- **Dock**: accesos rápidos y grupos de lanzamiento. Arrastra elementos a él.
- **Widgets**: tirador en el borde derecho o `Ctrl+Alt+W`.
- **ORBIT Command** (`Ctrl+Alt+Espacio`): busca apps, carpetas, documentos recientes, espacios, ajustes y acciones.
  Enter abre, Ctrl+Enter muestra en el Explorador.
- **ORBIT Studio** (`Ctrl+Alt+O`): todos los ajustes con vista previa en vivo. *Deshacer/Rehacer*, *Cancelar*
  (vuelve al estado al abrir Studio) y *Aplicar*.

## Funciones
- **Modo Fantasma** (`Ctrl+Alt+G` o doble clic en el fondo): oculta la interfaz y deja solo el fondo.
  Para salir: el mismo atajo, el botón «Salir del Modo Fantasma», doble clic o el icono de la bandeja.
- **Studio Silence**: al abrir Reason, Reaper, Ableton, Cubase, Studio One, FL Studio o Audacity, ORBIT se silencia
  y reduce sus efectos. No toca ASIO, drivers ni prioridades. Lista editable en Studio.
- **Cápsula del tiempo**: copias de toda tu configuración. Hay una automática al día (se conservan 10).
- **Organización inteligente**: propone paneles por categoría a partir del escritorio.
- **ORBIT Launch**: grupos que abren varias apps y carpetas en orden.
- **Rendimiento**: ECO, BALANCED o PREMIUM, y modo adaptativo opcional.

## Salidas de emergencia
- **Ctrl+Alt+Shift+F12** cierra ORBIT inmediatamente.
- Icono de la bandeja → *Salir* o *Reiniciar en modo seguro*.
- Menú Inicio → **KB - ORBIT (modo seguro)**.
- Si ORBIT se cerró de forma inesperada, el siguiente inicio ofrece el modo seguro.
- `KB-ORBIT.exe --reset` aparta la configuración actual (no la borra) y empieza de cero.

## Privacidad
Todo es local. Sin telemetría, sin cuentas, sin conexiones propias. Datos en `%LOCALAPPDATA%\CastroLabs\KB-ORBIT`.

## Desinstalar
Configuración de Windows → Aplicaciones → KB - ORBIT → Desinstalar. Se elimina el inicio automático;
el desinstalador pregunta si quieres borrar también tus datos.
