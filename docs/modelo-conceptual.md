Jugador {
    pk id_jugador,
    nombre_usuario,
    fecha_registro
}

Sesion {
    PK id_sesion,
    UQ cod_sesion,
    fecha_creacion,
    estado
}

Participante {
    PK id_participante,
    FK id_jugador,
    FK id_sesion,
    posicion,
    confirmado
}

juego {
    pk id_juego,
    tipo,
    cantidad_jugadores
}

Partida {
    PK id_partida
    FK id_juego
    FK id_sesion
    numero_partida
    fecha_inicio
    fecha_fin
    estado
    configuracion
}

EstadoPartida {
    PK, FK id_partida
    FK id_participante_turno
    tablero
    version
    fecha_actualizacion
}

Jugada {
    PK id_jugada
    FK id_partida
    FK id_participante
    numero_jugada
    accion
    fecha_jugada
}

Resultado {
    PK id_resultado
    FK id_partida
    FK id_participante
    resultado
}