import { useState } from "react";
import { Text } from "react-native";
import { Button, Card, useUI } from "../ui";

// Verbatim notice from expo-sqlite 58.0.18, vendor/sqlcipher/sqlite3.c,
// with the C comment markers removed. Recheck when the native dependency changes.
const notice = `SQLCipher
http://zetetic.net

Copyright (c) 2008-2024, ZETETIC LLC
All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are met:
    * Redistributions of source code must retain the above copyright
      notice, this list of conditions and the following disclaimer.
    * Redistributions in binary form must reproduce the above copyright
      notice, this list of conditions and the following disclaimer in the
      documentation and/or other materials provided with the distribution.
    * Neither the name of the ZETETIC LLC nor the
      names of its contributors may be used to endorse or promote products
      derived from this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY ZETETIC LLC ''AS IS'' AND ANY
EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED
WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL ZETETIC LLC BE LIABLE FOR ANY
DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES
(INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES;
LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND
ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS
SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.`;

export function SqlCipherNotice() {
  const u = useUI();
  const [open, setOpen] = useState(false);
  const action =
    u.lang === "ar"
      ? open
        ? "إخفاء الترخيص"
        : "عرض الترخيص"
      : u.lang === "pt"
        ? open
          ? "Ocultar licença"
          : "Mostrar licença"
        : open
          ? "Hide license"
          : "Show license";
  return (
    <Card>
      <Button
        title={action + " · SQLCipher Community 4.17.0"}
        onPress={() => setOpen(!open)}
      />
      {open && (
        <Text
          selectable
          accessibilityLanguage="en"
          style={{
            color: u.ink,
            fontSize: 16,
            lineHeight: 24,
            textAlign: "left",
            writingDirection: "ltr",
          }}
        >
          {notice}
        </Text>
      )}
    </Card>
  );
}
