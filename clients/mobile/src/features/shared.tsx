import { router } from "expo-router";
import { Button, Row, Txt, useUI } from "../ui";

export const guid =
  /^[\da-f]{8}-[\da-f]{4}-[\da-f]{4}-[\da-f]{4}-[\da-f]{12}$/i;
export function open(name: string, id: string) {
  if (guid.test(id))
    router.push({ pathname: "/section/[name]", params: { name, id } });
}
export function Status({ text }: { text: string }) {
  return text ? <Txt>{text}</Txt> : null;
}
export function Empty({ rows }: { rows?: unknown[] }) {
  const u = useUI();
  return rows?.length === 0 ? <Txt muted>{u.t("empty")}</Txt> : null;
}
export function Pager({
  page,
  set,
  more,
}: {
  page: number;
  set: (p: number) => void;
  more: boolean;
}) {
  const u = useUI();
  return (
    <Row>
      {page > 1 && <Button title={u.t("prev")} onPress={() => set(page - 1)} />}
      {more && <Button title={u.t("next")} onPress={() => set(page + 1)} />}
    </Row>
  );
}
